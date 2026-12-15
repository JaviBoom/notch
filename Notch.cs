using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
enum Vista { Raya, Pastilla, Musica, Calendario }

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

    static readonly CultureInfo Es = new CultureInfo("es-ES");
    readonly Random azar = new Random();
    readonly StackPanel barras;
    readonly DockPanel aviso;
    readonly Grid calendario;
    readonly Pila[] pilas = { new Pila(), new Pila(), new Pila() };
    SolidColorBrush color = Brushes.White; // sale de la carátula
    bool sonando, pideCalendario, enAviso;
    int bateria = -1, mesVisto;
    bool? enchufado;
    string mesPintado, medido;
    double anchoPastilla, ancho;
    bool tituloFijo = (int)(Registry.GetValue(ClaveNotch, "TituloFijo", 1) ?? 1) == 1;

    GlobalSystemMediaTransportControlsSessionManager gestor;
    Sesion sesion;
    string cancion = "";
    int intentosCaratula, tic;
    Vista vista;
    bool leyendo, sincronizando, hayMusica;
    DateTime abiertoHasta, pastillaHasta, encimaDesde = DateTime.MaxValue, ultimaVezSonando, ultimaSesion;

    T El<T>(string nombre) { return (T)win.FindName(nombre); }

    Notch(string ver)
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

        Colocar(Convert.ToDouble(Registry.GetValue(ClaveNotch, "X", null) ?? Centro(), CultureInfo.InvariantCulture));

        barras = El<StackPanel>("Barras"); aviso = El<DockPanel>("Aviso"); calendario = El<Grid>("Calendario");
        El<Border>("PilaAviso").Child = pilas[0]; El<Border>("PilaMusica").Child = pilas[1]; El<Border>("PilaCalendario").Child = pilas[2];
        for (int i = 0; i < 4; i++)
            barras.Children.Add(new Border { Width = 2.5, Height = 3, CornerRadius = new CornerRadius(1.25), Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Center });

        El<Button>("VerCalendario").Click += (o, e) => pideCalendario = true;
        El<Button>("VerMusica").Click += (o, e) => pideCalendario = false;
        El<Button>("MesAnterior").Click += (o, e) => { mesVisto--; PintarMes(); };
        El<Button>("MesSiguiente").Click += (o, e) => { mesVisto++; PintarMes(); };

        anterior.Click += (o, e) => Orden(s => s.TrySkipPreviousAsync().Esperar());
        siguiente.Click += (o, e) => Orden(s => s.TrySkipNextAsync().Esperar());
        pausa.Click += (o, e) =>
        {
            pausa.Content = sonando ? "\uE768" : "\uE769"; // sin esperar a que conteste el reproductor
            Orden(s => s.TryTogglePlayPauseAsync().Esperar());
        };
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
        El<MenuItem>("Fijo").IsChecked = tituloFijo;
        El<MenuItem>("Fijo").Click += (o, e) =>
        {
            tituloFijo = El<MenuItem>("Fijo").IsChecked;
            Registry.SetValue(ClaveNotch, "TituloFijo", tituloFijo ? 1 : 0);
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

        // Para ver una vista sin tocar el ratón: Notch.exe --ver musica | calendario | bateria
        if (ver == "bateria") win.Dispatcher.InvokeAsync(async () => { await Task.Delay(4000); Avisar("Cargando"); });
        else if (ver != null) { pideCalendario = ver == "calendario"; abiertoHasta = DateTime.Now.AddSeconds(8); }
    }

    double Centro() { return (SystemParameters.PrimaryScreenWidth - win.Width) / 2; }

    void Colocar(double x)
    {
        win.Left = Math.Max(0, Math.Min(SystemParameters.PrimaryScreenWidth - win.Width, x));
        win.Top = 0;
    }

    void GuardarX() { Registry.SetValue(ClaveNotch, "X", win.Left.ToString(CultureInfo.InvariantCulture)); }

    void Tic()
    {
        if (tic++ % 5 == 0) LeerMusica();

        if (tic % 10 == 1) LeerReloj();

        bool ver = !Win32.PantallaCompleta();
        if (ver && !win.IsVisible) win.Show();
        else if (!ver && win.IsVisible) { Poner(Vista.Raya); win.Hide(); }
        if (!ver) return;

        bool ocupado = menu.IsOpen || Mouse.Captured != null;
        bool encima = pastilla.IsMouseOver && (DateTime.Now - encimaDesde).TotalMilliseconds > 200;
        if (encima || (ocupado && vista >= Vista.Musica)) abiertoHasta = new DateTime(Math.Max(abiertoHasta.Ticks, DateTime.Now.AddMilliseconds(250).Ticks));
        Poner(DateTime.Now < abiertoHasta ? (hayMusica && !pideCalendario ? Vista.Musica : Vista.Calendario) : DateTime.Now < pastillaHasta || (tituloFijo && hayMusica) ? Vista.Pastilla : Vista.Raya);
    }

    void Poner(Vista v)
    {
        bool asomando = DateTime.Now < pastillaHasta;
        if (enAviso && !asomando)
        {
            enAviso = false;
            if (vista == Vista.Pastilla) { Ver(mini, true); Ver(aviso, false); }
        }
        // Las barritas solo salen al cambiar de canción: fijas distraen y gastan batería
        barras.Visibility = asomando ? Visibility.Visible : Visibility.Collapsed;
        if (v == Vista.Pastilla && asomando && sonando) MoverBarras();
        MedirPastilla(asomando);
        if (!hayMusica) linea.Width = 0;
        El<Button>("VerMusica").Visibility = hayMusica ? Visibility.Visible : Visibility.Hidden;
        if (v == vista)
        {
            if (v == Vista.Pastilla && ancho != anchoPastilla) Animar(pastilla, FrameworkElement.WidthProperty, ancho = anchoPastilla, 300, new QuinticEase());
            return;
        }

        bool crece = v > vista;
        vista = v;
        if (v == Vista.Musica) LeerVolumen();
        if (v < Vista.Musica) { pideCalendario = false; mesVisto = 0; PintarMes(); }

        double[] alto = { 6, 24, 178, 206 }, radio = { 4, 12, 28, 28 };
        ancho = v == Vista.Raya ? AnchoRaya : v == Vista.Pastilla ? anchoPastilla : 380;
        double r = radio[(int)v];
        pastilla.CornerRadius = new CornerRadius(0, 0, r, r);
        // Al abrirse se pasa un pelín y vuelve, como un muelle; al cerrarse no
        var curva = crece ? (EasingFunctionBase)new BackEase { Amplitude = 0.3 } : new QuinticEase();
        Animar(pastilla, FrameworkElement.WidthProperty, ancho, 380, curva);
        Animar(pastilla, FrameworkElement.HeightProperty, alto[(int)v], 380, curva);
        Ver(El<Grid>("Raya"), v == Vista.Raya);
        Ver(mini, v == Vista.Pastilla && !enAviso);
        Ver(aviso, v == Vista.Pastilla && enAviso);
        Ver(grande, v == Vista.Musica);
        Ver(calendario, v == Vista.Calendario);
    }

    void MedirPastilla(bool conBarras)
    {
        string clave = enAviso + "|" + conBarras + "|" + tituloMini.Text;
        if (clave == medido) return;
        medido = clave;
        var t = new TextBlock { Text = tituloMini.Text, FontSize = tituloMini.FontSize, FontFamily = win.FontFamily };
        t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        // márgenes + carátula + barritas
        anchoPastilla = enAviso ? 230 : Math.Min(240, Math.Ceiling(t.DesiredSize.Width) + 46 + (conBarras ? 28 : 0));
    }

    static void Ver(UIElement que, bool si)
    {
        que.IsHitTestVisible = si;
        Animar(que, UIElement.OpacityProperty, si ? 1 : 0, si ? 300 : 90, new QuinticEase());
    }

    static void Animar(UIElement que, DependencyProperty prop, double a, int ms, IEasingFunction curva)
    {
        que.BeginAnimation(prop, new DoubleAnimation(a, TimeSpan.FromMilliseconds(ms)) { EasingFunction = curva });
    }

    // De adorno: se mueven mientras suena, no siguen el sonido de verdad
    void MoverBarras()
    {
        foreach (Border b in barras.Children)
        {
            b.Background = color;
            Animar(b, FrameworkElement.HeightProperty, azar.Next(3, 15), 140, null);
        }
    }

    void Asomar(bool deBateria)
    {
        enAviso = deBateria;
        pastillaHasta = DateTime.Now.AddSeconds(3);
        if (vista == Vista.Pastilla) { Ver(mini, !deBateria); Ver(aviso, deBateria); }
    }

    void Avisar(string texto)
    {
        El<TextBlock>("TextoAviso").Text = texto;
        Asomar(true);
    }

    void LeerReloj()
    {
        var ahora = DateTime.Now;
        El<TextBlock>("Hora").Text = ahora.ToString("H:mm", Es);
        El<TextBlock>("DiaSemana").Text = Mayuscula(ahora.ToString("dddd", Es));
        El<TextBlock>("Fecha").Text = ahora.ToString("d 'de' MMMM", Es);
        El<Button>("VerCalendario").Content = ahora.ToString("H:mm", Es) + "  ·  " + ahora.ToString("ddd d MMM", Es).Replace(".", "");
        PintarMes();

        Win32.Energia e;
        bool hay = Win32.GetSystemPowerStatus(out e) && (e.Bateria & 128) == 0 && e.Porcentaje <= 100; // el sobremesa no tiene
        foreach (var p in pilas) p.Visibility = hay ? Visibility.Visible : Visibility.Collapsed;
        if (!hay) return;
        bool corriente = e.Corriente == 1;
        foreach (var p in pilas) p.Pintar(e.Porcentaje, corriente);
        if (corriente && enchufado == false) Avisar(e.Porcentaje == 100 ? "Cargada" : "Cargando");
        if (QuedaPoca(bateria, e.Porcentaje, corriente)) Avisar("Queda poca batería");
        bateria = e.Porcentaje;
        enchufado = corriente;
    }

    static bool QuedaPoca(int antes, int ahora, bool corriente)
    {
        return !corriente && ((antes > 20 && ahora <= 20) || (antes > 10 && ahora <= 10));
    }

    static string Mayuscula(string s) { return char.ToUpper(s[0], Es) + s.Substring(1); }

    // Casillas vacías antes del día 1, con la semana empezando en lunes
    static int Hueco(DateTime primero) { return ((int)primero.DayOfWeek + 6) % 7; }

    void PintarMes()
    {
        var hoy = DateTime.Today;
        var mes = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(mesVisto);
        string clave = hoy.ToString("d", Es) + mes.ToString("d", Es);
        if (clave == mesPintado) return;
        mesPintado = clave;

        El<TextBlock>("Mes").Text = Mayuscula(mes.ToString("MMMM yyyy", Es));
        var dias = El<UniformGrid>("Dias");
        dias.Children.Clear();
        var apagado = new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x93));
        foreach (char d in "LMXJVSD") dias.Children.Add(Casilla(d.ToString(), apagado, false));
        for (int i = Hueco(mes); i > 0; i--) dias.Children.Add(new Border());
        for (var d = mes; d.Month == mes.Month; d = d.AddDays(1))
            dias.Children.Add(Casilla(d.Day.ToString(), Hueco(d) > 4 && d != hoy ? apagado : Brushes.White, d == hoy));
    }

    static Border Casilla(string texto, Brush tinta, bool hoy)
    {
        return new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(10),
            Background = hoy ? new SolidColorBrush(Pila.Rojo) : null,
            Child = new TextBlock
            {
                Text = texto, FontSize = 11, Foreground = tinta, FontWeight = hoy ? FontWeights.Bold : FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
    }

    async void Orden(Func<Sesion, Task<bool>> accion)
    {
        if (sesion == null) return;
        try { await accion(sesion); } catch (Exception) { } // el reproductor se acaba de cerrar: LeerMusica lo detecta
    }

    // Entre canción y canción el navegador desaparece un par de segundos: no hay que tomarlo como que se acabó la música
    void SinMusica()
    {
        if (DateTime.Now - ultimaSesion < TimeSpan.FromSeconds(5)) return;
        hayMusica = sonando = false;
        cancion = "";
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
            if (sesion == null) { SinMusica(); return; }

            var info = sesion.GetPlaybackInfo();
            sonando = info.PlaybackStatus == Estado.Playing;
            if (sonando) ultimaVezSonando = DateTime.Now;

            var datos = await sesion.TryGetMediaPropertiesAsync().Esperar();
            if (string.IsNullOrEmpty(datos.Title)) { SinMusica(); return; }
            ultimaSesion = DateTime.Now;
            hayMusica = DateTime.Now - ultimaVezSonando < MaxEnPausa;

            string nueva = datos.Title + "|" + datos.Artist;
            if (nueva != cancion)
            {
                cancion = nueva;
                titulo.Text = tituloMini.Text = datos.Title;
                artista.Text = datos.Artist;
                PonerCaratula(null);
                intentosCaratula = 6; // la carátula suele llegar un poco después que el título
                El<Button>("VerMusica").Content = datos.Title;
                if (hayMusica) Asomar(false);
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
            linea.Width = 0;
            linea.Background = color;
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
            if (vista == Vista.Musica) LeerVolumen();
        }
        catch (Exception) { sesion = null; SinMusica(); } // el reproductor se cerró a mitad: se reintenta en medio segundo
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
        color = img == null ? Brushes.White : new SolidColorBrush(Destacado((BitmapSource)img));
        sinCaratula.Visibility = img == null ? Visibility.Visible : Visibility.Hidden;
    }

    // El color que más destaca de la carátula, aclarado para que se lea sobre negro
    static Color Destacado(BitmapSource img)
    {
        var bmp = new FormatConvertedBitmap(img, PixelFormats.Bgr32, null, 0);
        var px = new byte[bmp.PixelWidth * bmp.PixelHeight * 4];
        bmp.CopyPixels(px, bmp.PixelWidth * 4, 0);
        double r = 0, g = 0, b = 0;
        for (int i = 0; i < px.Length; i += 4)
        {
            double viveza = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])) - Math.Min(px[i], Math.Min(px[i + 1], px[i + 2]));
            double peso = 1 + viveza * viveza;
            b += px[i] * peso; g += px[i + 1] * peso; r += px[i + 2] * peso;
        }
        double k = 235 / Math.Max(1, Math.Max(r, Math.Max(g, b)));
        return r + g + b == 0 ? Colors.White : Color.FromRgb((byte)(r * k), (byte)(g * k), (byte)(b * k));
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
            && Tiempo(65) == "1:05" && Tiempo(3661) == "1:01:01"
            && Hueco(new DateTime(2026, 12, 1)) == 1 && Hueco(new DateTime(2026, 11, 1)) == 6
            && QuedaPoca(21, 20, false) && QuedaPoca(11, 10, false) && !QuedaPoca(20, 19, false) && !QuedaPoca(-1, 15, false) && !QuedaPoca(21, 20, true);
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
            new Notch(args.Length == 2 && args[0] == "--ver" ? args[1] : null);
            return app.Run();
        }
    }
}

// El dibujo de la batería con su porcentaje
class Pila : StackPanel
{
    public static readonly Color Rojo = Color.FromRgb(0xFF, 0x45, 0x3A);
    static readonly Color Verde = Color.FromRgb(0x30, 0xD1, 0x58);
    readonly TextBlock texto = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly Border carga = new Border { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };

    public Pila()
    {
        var gris = new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x93));
        Orientation = Orientation.Horizontal;
        Children.Add(texto);
        Children.Add(new Border { Width = 25, Height = 13, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = gris, Padding = new Thickness(1.5), Child = carga });
        Children.Add(new Border { Width = 2, Height = 5, CornerRadius = new CornerRadius(0, 1, 1, 0), Background = gris, Margin = new Thickness(1, 0, 0, 0) });
    }

    public void Pintar(int porcentaje, bool corriente)
    {
        var tinta = new SolidColorBrush(corriente ? Verde : porcentaje <= 20 ? Rojo : Colors.White);
        texto.Text = porcentaje + " %";
        texto.Foreground = corriente || porcentaje <= 20 ? tinta : Brushes.White;
        carga.Background = tinta;
        carga.Width = Math.Max(2, 20 * porcentaje / 100.0);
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
    [StructLayout(LayoutKind.Sequential)] public struct Energia { public byte Corriente, Bateria, Porcentaje, Ahorro; public int Queda, Total; }
    [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out Energia e);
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
