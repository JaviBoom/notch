using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Media.Control;
using Estado = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
using Sesion = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

// En reposo es una raya para no tapar nada; la pastilla asoma al cambiar de canción
enum Vista { Raya, Pastilla, Abierto }

class Notch
{
    const double AnchoRaya = 120;
    const string ClaveInicio = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    const string ClaveNotch = @"HKEY_CURRENT_USER\Software\Notch";
    static readonly TimeSpan MaxEnPausa = TimeSpan.FromMinutes(5);

    readonly Window win;
    readonly Border pastilla, caratula, caratulaMini, linea;
    readonly Grid mini, grande;
    readonly TextBlock titulo, tituloMini, artista, llevas, total, sinCaratula;
    readonly Button anterior, pausa, siguiente, silencio;
    readonly Slider progreso, volumen;
    readonly DockPanel filaProgreso;
    readonly ContextMenu menu;

    GlobalSystemMediaTransportControlsSessionManager gestor;
    Sesion sesion;
    string cancion = "";
    int intentosCaratula, tic;
    Vista vista;
    bool leyendo, sincronizando, hayMusica;
    DateTime abiertoHasta, pastillaHasta, encimaDesde = DateTime.MaxValue, ultimaVezSonando;

    T El<T>(string nombre) { return (T)win.FindName(nombre); }

    Notch()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Notch.xaml"))
            win = (Window)XamlReader.Load(s);
        pastilla = El<Border>("Pastilla"); caratula = El<Border>("Caratula"); caratulaMini = El<Border>("CaratulaMini"); linea = El<Border>("Linea");
        mini = El<Grid>("Mini"); grande = El<Grid>("Grande");
        titulo = El<TextBlock>("Titulo"); tituloMini = El<TextBlock>("TituloMini"); artista = El<TextBlock>("Artista");
        llevas = El<TextBlock>("Llevas"); total = El<TextBlock>("Total"); sinCaratula = El<TextBlock>("SinCaratula");
        anterior = El<Button>("Anterior"); pausa = El<Button>("Pausa"); siguiente = El<Button>("Siguiente"); silencio = El<Button>("Silencio");
        progreso = El<Slider>("Progreso"); volumen = El<Slider>("Volumen");
        filaProgreso = El<DockPanel>("FilaProgreso"); menu = El<ContextMenu>("Menu");

        Colocar(Convert.ToDouble(Registry.GetValue(ClaveNotch, "X", null) ?? Centro(), System.Globalization.CultureInfo.InvariantCulture));

        anterior.Click += (o, e) => Orden(s => s.TrySkipPreviousAsync().Esperar());
        siguiente.Click += (o, e) => Orden(s => s.TrySkipNextAsync().Esperar());
        pausa.Click += (o, e) => Orden(s => s.TryTogglePlayPauseAsync().Esperar());
        progreso.PreviewMouseLeftButtonUp += (o, e) =>
        {
            long t = TimeSpan.FromSeconds(progreso.Value).Ticks;
            Orden(s => s.TryChangePlaybackPositionAsync(t).Esperar());
        };
        volumen.ValueChanged += (o, e) => { if (!sincronizando) Audio.Usar(v => v.SetMasterVolumeLevelScalar((float)(volumen.Value / 100), Guid.Empty)); };
        silencio.Click += (o, e) => { Audio.Usar(v => { bool m; v.GetMute(out m); v.SetMute(!m, Guid.Empty); }); LeerVolumen(); };
        pastilla.MouseWheel += (o, e) => { LeerVolumen(); volumen.Value += e.Delta > 0 ? 2 : -2; };

        pastilla.MouseEnter += (o, e) => encimaDesde = DateTime.Now;
        pastilla.MouseLeave += (o, e) => encimaDesde = DateTime.MaxValue;
        pastilla.MouseLeftButtonDown += (o, e) =>
        {
            win.DragMove(); // vuelve al soltar el ratón
            Colocar(win.Left);
            GuardarX();
        };

        menu.Opened += (o, e) =>
        {
            Win32.SetForegroundWindow(new WindowInteropHelper(win).Handle); // si no, el menú no se cierra al hacer clic fuera
            El<MenuItem>("Inicio").IsChecked = Registry.GetValue(ClaveInicio, "Notch", null) != null;
        };
        El<MenuItem>("Centrar").Click += (o, e) => { Colocar(Centro()); GuardarX(); };
        El<MenuItem>("Cerrar").Click += (o, e) => Application.Current.Shutdown();
        El<MenuItem>("Inicio").Click += (o, e) =>
        {
            if (El<MenuItem>("Inicio").IsChecked)
                Registry.SetValue(ClaveInicio, "Notch", "\"" + Assembly.GetExecutingAssembly().Location + "\"");
            else
                using (var k = Registry.CurrentUser.OpenSubKey(ClaveInicio.Substring(18), true)) k.DeleteValue("Notch", false);
        };

        win.SourceInitialized += (o, e) =>
        {
            var h = new WindowInteropHelper(win).Handle;
            // No roba el foco al hacer clic ni sale en Alt+Tab
            Win32.SetWindowLong(h, -20, Win32.GetWindowLong(h, -20) | 0x08000000 | 0x80);
        };
        new WindowInteropHelper(win).EnsureHandle();

        var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        reloj.Tick += (o, e) => Tic();
        reloj.Start();
    }

    double Centro() { return (SystemParameters.PrimaryScreenWidth - win.Width) / 2; }

    void Colocar(double x)
    {
        win.Left = Math.Max(0, Math.Min(SystemParameters.PrimaryScreenWidth - win.Width, x));
        win.Top = 0;
    }

    void GuardarX() { Registry.SetValue(ClaveNotch, "X", win.Left.ToString(System.Globalization.CultureInfo.InvariantCulture)); }

    void Tic()
    {
        if (tic++ % 5 == 0) LeerMusica();

        bool ver = hayMusica && !Win32.PantallaCompleta();
        if (ver && !win.IsVisible) win.Show();
        else if (!ver && win.IsVisible) { Poner(Vista.Raya); win.Hide(); }
        if (!ver) return;

        bool ocupado = menu.IsOpen || Mouse.Captured != null;
        bool encima = pastilla.IsMouseOver && (DateTime.Now - encimaDesde).TotalMilliseconds > 200;
        if (encima || (ocupado && vista == Vista.Abierto)) abiertoHasta = DateTime.Now.AddMilliseconds(250);
        Poner(DateTime.Now < abiertoHasta ? Vista.Abierto : DateTime.Now < pastillaHasta ? Vista.Pastilla : Vista.Raya);
    }

    void Poner(Vista v)
    {
        if (v == vista) return;
        vista = v;
        bool abierto = v == Vista.Abierto;
        if (abierto) LeerVolumen();
        grande.IsHitTestVisible = abierto;
        Animar(pastilla, FrameworkElement.WidthProperty, abierto ? 380 : v == Vista.Pastilla ? 230 : AnchoRaya, 260);
        Animar(pastilla, FrameworkElement.HeightProperty, abierto ? 150 : v == Vista.Pastilla ? 30 : 6, 260);
        Animar(grande, UIElement.OpacityProperty, abierto ? 1 : 0, abierto ? 260 : 100);
        Animar(mini, UIElement.OpacityProperty, v == Vista.Pastilla ? 1 : 0, v == Vista.Pastilla ? 260 : 100);
        Animar(linea, UIElement.OpacityProperty, v == Vista.Raya ? 1 : 0, v == Vista.Raya ? 260 : 100);
    }

    static void Animar(UIElement que, DependencyProperty prop, double a, int ms)
    {
        que.BeginAnimation(prop, new DoubleAnimation(a, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new QuinticEase() });
    }

    async void Orden(Func<Sesion, Task<bool>> accion)
    {
        if (sesion == null) return;
        try { await accion(sesion); } catch (Exception) { } // el reproductor se acaba de cerrar: LeerMusica lo detecta
    }

    async void LeerMusica()
    {
        if (leyendo) return;
        leyendo = true;
        try
        {
            if (gestor == null) gestor = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().Esperar();
            // La que está sonando manda; si no suena ninguna, la última que usó Windows
            sesion = gestor.GetSessions().FirstOrDefault(s => s.GetPlaybackInfo().PlaybackStatus == Estado.Playing) ?? gestor.GetCurrentSession();
            if (sesion == null) { hayMusica = false; cancion = ""; return; }

            var info = sesion.GetPlaybackInfo();
            bool sonando = info.PlaybackStatus == Estado.Playing;
            if (sonando) ultimaVezSonando = DateTime.Now;

            var datos = await sesion.TryGetMediaPropertiesAsync().Esperar();
            hayMusica = !string.IsNullOrEmpty(datos.Title) && DateTime.Now - ultimaVezSonando < MaxEnPausa;

            string nueva = datos.Title + "|" + datos.Artist;
            if (nueva != cancion)
            {
                cancion = nueva;
                titulo.Text = tituloMini.Text = datos.Title;
                artista.Text = datos.Artist;
                PonerCaratula(null);
                intentosCaratula = 6; // la carátula suele llegar un poco después que el título
                if (hayMusica) pastillaHasta = DateTime.Now.AddSeconds(3);
            }
            if (intentosCaratula > 0)
            {
                intentosCaratula--;
                if (datos.Thumbnail != null) PonerCaratula(await LeerImagen(datos.Thumbnail));
            }

            pausa.Content = sonando ? "" : "";
            anterior.IsEnabled = info.Controls.IsPreviousEnabled;
            siguiente.IsEnabled = info.Controls.IsNextEnabled;
            progreso.IsHitTestVisible = info.Controls.IsPlaybackPositionEnabled;
            caratulaMini.Opacity = tituloMini.Opacity = sonando ? 1 : 0.5;

            var t = sesion.GetTimelineProperties();
            double fin = (t.EndTime - t.StartTime).TotalSeconds;
            filaProgreso.Visibility = fin > 0 ? Visibility.Visible : Visibility.Hidden;
            linea.Width = AnchoRaya;
            if (fin > 0)
            {
                if (Mouse.LeftButton != MouseButtonState.Pressed || !progreso.IsMouseOver)
                {
                    progreso.Maximum = fin;
                    progreso.Value = Posicion((t.Position - t.StartTime).TotalSeconds, t.LastUpdatedTime, DateTimeOffset.Now, sonando, info.PlaybackRate ?? 1, fin);
                }
                llevas.Text = Tiempo(progreso.Value);
                total.Text = Tiempo(fin);
                linea.Width = AnchoRaya * progreso.Value / fin;
            }
            if (vista == Vista.Abierto) LeerVolumen();
        }
        catch (Exception) { sesion = null; hayMusica = false; } // el reproductor se cerró a mitad: se reintenta en medio segundo
        finally { leyendo = false; }
    }

    // Windows solo avisa de la posición de vez en cuando; entre avisos se calcula con el reloj
    static double Posicion(double pos, DateTimeOffset leida, DateTimeOffset ahora, bool sonando, double ritmo, double fin)
    {
        if (sonando && leida.Year > 2000) pos += (ahora - leida).TotalSeconds * ritmo;
        return Math.Max(0, Math.Min(fin, pos));
    }

    static string Tiempo(double s)
    {
        var t = TimeSpan.FromSeconds(s);
        return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
    }

    static async Task<ImageSource> LeerImagen(Windows.Storage.Streams.IRandomAccessStreamReference origen)
    {
        try
        {
            byte[] bytes;
            using (var entrada = await origen.OpenReadAsync().Esperar())
            using (var lector = new Windows.Storage.Streams.DataReader(entrada))
            {
                await lector.LoadAsync((uint)entrada.Size).Esperar();
                bytes = new byte[lector.UnconsumedBufferLength];
                lector.ReadBytes(bytes);
            }
            using (var memoria = new MemoryStream(bytes))
            {
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.DecodePixelHeight = 176;
                img.StreamSource = memoria;
                img.EndInit();
                return img;
            }
        }
        catch (Exception) { return null; } // sin carátula o formato raro: se queda el icono
    }

    void PonerCaratula(ImageSource img)
    {
        Brush fondo = img == null ? (Brush)new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A)) : new ImageBrush(img) { Stretch = Stretch.UniformToFill };
        caratula.Background = caratulaMini.Background = fondo;
        sinCaratula.Visibility = img == null ? Visibility.Visible : Visibility.Hidden;
    }

    void LeerVolumen()
    {
        if (Mouse.LeftButton == MouseButtonState.Pressed && volumen.IsMouseOver) return;
        Audio.Usar(v =>
        {
            float n; bool m;
            v.GetMasterVolumeLevelScalar(out n); v.GetMute(out m);
            sincronizando = true;
            volumen.Value = Math.Round(n * 100);
            sincronizando = false;
            silencio.Content = m ? "" : "";
            volumen.Opacity = m ? 0.4 : 1;
        });
    }

    static int Prueba()
    {
        var a = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        bool bien = Posicion(10, a, a.AddSeconds(5), true, 1, 100) == 15
            && Posicion(10, a, a.AddSeconds(5), false, 1, 100) == 10
            && Posicion(98, a, a.AddSeconds(5), true, 1, 100) == 100
            && Posicion(10, new DateTimeOffset(1601, 1, 1, 0, 0, 0, TimeSpan.Zero), a, true, 1, 100) == 10
            && Tiempo(65) == "1:05" && Tiempo(3661) == "1:01:01";
        return bien ? 0 : 1;
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--prueba")) return Prueba();
        bool primero;
        using (new Mutex(true, "NotchMusica", out primero))
        {
            if (!primero) return 0;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            new Notch();
            return app.Run();
        }
    }
}

static class Asincrono
{
    // El AsTask de .NET necesita el SDK de Windows para compilar; esto hace lo mismo sin instalar nada
    public static Task<T> Esperar<T>(this Windows.Foundation.IAsyncOperation<T> op)
    {
        var t = new TaskCompletionSource<T>();
        op.Completed = (o, estado) => { try { t.SetResult(o.GetResults()); } catch (Exception e) { t.SetException(e); } };
        return t.Task;
    }
}

static class Win32
{
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);

    // ponytail: solo mira la pantalla principal, que es donde vive el notch
    public static bool PantallaCompleta()
    {
        var h = GetForegroundWindow();
        Rect r;
        if (h == IntPtr.Zero || !GetWindowRect(h, out r)) return false;
        if (r.L > 0 || r.T > 0 || r.R < GetSystemMetrics(0) || r.B < GetSystemMetrics(1)) return false;
        var clase = new StringBuilder(64);
        GetClassName(h, clase, 64);
        // El escritorio, Alt+Tab y el menú Inicio también ocupan toda la pantalla
        return !new[] { "Progman", "WorkerW", "XamlExplorerHostIslandWindow", "Windows.UI.Core.CoreWindow" }.Contains(clase.ToString());
    }
}

static class Audio
{
    // Se pide el dispositivo cada vez para seguir al que esté activo (cascos, altavoces)
    public static void Usar(Action<IAudioEndpointVolume> accion)
    {
        try
        {
            IMMDevice d; object v;
            var id = typeof(IAudioEndpointVolume).GUID;
            ((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(0, 1, out d);
            d.Activate(ref id, 23, IntPtr.Zero, out v);
            accion((IAudioEndpointVolume)v);
        }
        catch (COMException) { } // no hay ninguna salida de audio conectada
    }
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    void EnumAudioEndpoints(int flujo, int estado, out IntPtr lista);
    void GetDefaultAudioEndpoint(int flujo, int papel, out IMMDevice d);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    void Activate(ref Guid id, int contexto, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object v);
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    void RegisterControlChangeNotify(IntPtr n);
    void UnregisterControlChangeNotify(IntPtr n);
    void GetChannelCount(out int n);
    void SetMasterVolumeLevel(float db, [MarshalAs(UnmanagedType.LPStruct)] Guid g);
    void SetMasterVolumeLevelScalar(float n, [MarshalAs(UnmanagedType.LPStruct)] Guid g);
    void GetMasterVolumeLevel(out float db);
    void GetMasterVolumeLevelScalar(out float n);
    void SetChannelVolumeLevel(int c, float db, [MarshalAs(UnmanagedType.LPStruct)] Guid g);
    void SetChannelVolumeLevelScalar(int c, float n, [MarshalAs(UnmanagedType.LPStruct)] Guid g);
    void GetChannelVolumeLevel(int c, out float db);
    void GetChannelVolumeLevelScalar(int c, out float n);
    void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, [MarshalAs(UnmanagedType.LPStruct)] Guid g);
    void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
