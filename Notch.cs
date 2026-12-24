using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Media.Control;
using Windows.Media.Devices;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
using Repeticion = Windows.Media.MediaPlaybackAutoRepeatMode;
using Estado = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
using Sesion = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

// El color de lo que se pinta sobre la barra, según si es oscura o clara
[assembly: AssemblyTitle("Notch")]
[assembly: AssemblyProduct("Notch")]
[assembly: AssemblyCopyright("Javier Merino Jabalera, licencia MIT")]
[assembly: AssemblyVersion("0.23.0")]

// La barra está escrita en español. En un Windows en otro idioma se enseña en inglés
static class Idioma
{
    public static bool Ingles = EnIngles(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Notch", "Idioma", null) as string, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    static readonly CultureInfo es = new CultureInfo("es-ES"), en = new CultureInfo("en-US");
    public static CultureInfo Cultura { get { return Ingles ? en : es; } }

    // Con «--idioma es» o «--idioma en» se elige; si no, manda el de Windows
    public static bool EnIngles(string elegido, string deWindows)
    {
        return elegido == "en" || elegido != "es" && !new[] { "es", "ca", "gl", "eu" }.Contains(deWindows);
    }

    public static string Tr(string texto)
    {
        string otro;
        return Ingles && Textos.Ingles.TryGetValue(texto, out otro) ? otro : texto;
    }

    // Los textos de Notch.xaml, antes de leerlo
    public static string Traducir(string xaml)
    {
        return !Ingles ? xaml : Regex.Replace(xaml, "\\b(Text|Content|Header|ToolTip|AutomationProperties\\.Name)=\"([^\"{&]+)\"", m => m.Groups[1].Value + "=\"" + Tr(m.Groups[2].Value) + "\"");
    }
}

static class Tono
{
    public static bool Claro;
    static readonly SolidColorBrush Negra = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A));
    public static SolidColorBrush Tinta { get { return Claro ? Negra : Brushes.White; } }
    static readonly SolidColorBrush SuaveNegra = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)), SuaveBlanca = new SolidColorBrush(Color.FromRgb(0xC0, 0xC0, 0xC0));
    public static SolidColorBrush Suave { get { return Claro ? SuaveNegra : SuaveBlanca; } } // siempre la misma: una nueva obliga a repintar
    public static Color Velo(byte fuerza) { var c = Tinta.Color; return Color.FromArgb(fuerza, c.R, c.G, c.B); }
}

enum Vista { Nada, Musica, Bluetooth, Red, Sonido, Bateria, Calendario, Avisos, Equipo, Claude, Mesa }

partial class Notch
{
    const string ClaveInicio = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    const string ClaveNotch = @"HKEY_CURRENT_USER\Software\Notch";
    static readonly TimeSpan MaxEnPausa = TimeSpan.FromMinutes(5), Paciencia = TimeSpan.FromSeconds(15);
    static CultureInfo Es { get { return Idioma.Cultura; } }

    readonly Window win, winPaneles;
    readonly IntPtr ventana, ventanaPaneles;
    readonly Border musica, sistema, caratula, caratulaMini, linea;
    readonly TextBlock titulo, tituloMini, artista, artistaMini, llevas, total, sinCaratula;
    readonly Button anterior, pausa, pausaMini, siguiente, silencio, silencioSistema;
    readonly Slider progreso;
    readonly Slider[] volumenes;
    readonly DockPanel filaProgreso;
    readonly ContextMenu menu;
    readonly Pila pila = new Pila(37, 17, true), pilaGrande = new Pila(74, 36, false);
    readonly Dictionary<Vista, Border> zonas = new Dictionary<Vista, Border>(), paneles = new Dictionary<Vista, Border>();
    readonly StackPanel[] barras;
    readonly Border isla;
    readonly Anillos anillos = new Anillos(24, 3, 0.05, Equipo.Azul, Equipo.Verde), anillosGrandes = new Anillos(104, 10, 0.01, Equipo.Azul, Equipo.Verde, Equipo.Naranja);
    string islaQue = "";
    Action islaAccion; // lo que hace al pulsarla
    DateTime islaHasta;
    double libre;
    int volumenAntes = -1;
    readonly Random azar = new Random();
    double pico = 0.1;
    volatile bool oculta; // hay un juego o un vídeo a pantalla completa
    bool enchufado, ahorro, animar; // las animaciones continuas solo van con el cargador puesto y sin ahorro de energía
    int repintarHasta;

    GlobalSystemMediaTransportControlsSessionManager gestor;
    Sesion sesion;
    string cancion = "", mesPintado, avisosPintados;
    string origen = ""; // el programa que suena
    int intentosCaratula, tic, mesVisto;
    Vista vista, vistaForzada;
    DateTime leyendo, leyendoAvisos; // desde cuándo; si Windows no contesta en 15 s se vuelve a intentar
    bool sincronizando, hayMusica, sonando, sincBrillo, mandandoBrillo;
    int brilloPedido;
    DateTime abiertoHasta, encimaDesde, ultimaVezSonando = DateTime.Now, ultimaSesion;
    SolidColorBrush color = Brushes.White; // sale de la carátula
    volatile Barra barra; // lo rellena otro hilo
    Win32.PorEvento alCambiarVentana; // guardado aquí para que .NET no lo recoja mientras Windows lo usa
    readonly AutoResetEvent despierta = new AutoResetEvent(false);
    readonly Iconos espejo = new Iconos();
    HashSet<string> conAvisos = new HashSet<string>();
    bool iconosPropios = (int)(Registry.GetValue(ClaveNotch, "Iconos", 1) ?? 1) == 1;

    T El<T>(string nombre) { return (T)win.FindName(nombre); }

    Notch(string ver)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Notch.xaml"))
        using (var texto = new StreamReader(s))
            win = (Window)XamlReader.Parse(Idioma.Traducir(texto.ReadToEnd()));
        Aero.Vestir(win.Resources);
        win.Resources["IconoBoton"] = Aero.Plantilla();
        musica = El<Border>("Musica"); sistema = El<Border>("Sistema"); 
        caratula = El<Border>("Caratula"); caratulaMini = El<Border>("CaratulaMini"); linea = El<Border>("Linea");
        titulo = El<TextBlock>("Titulo"); tituloMini = El<TextBlock>("TituloMini"); artista = El<TextBlock>("Artista"); artistaMini = El<TextBlock>("ArtistaMini");
        llevas = El<TextBlock>("Llevas"); total = El<TextBlock>("Total"); sinCaratula = El<TextBlock>("SinCaratula");
        anterior = El<Button>("Anterior"); pausa = El<Button>("Pausa"); pausaMini = El<Button>("PausaMini"); siguiente = El<Button>("Siguiente");
        silencio = El<Button>("Silencio"); silencioSistema = El<Button>("SilencioSistema");
        progreso = El<Slider>("Progreso"); volumenes = new[] { El<Slider>("Volumen"), El<Slider>("VolumenSistema") };
        filaProgreso = El<DockPanel>("FilaProgreso"); menu = El<ContextMenu>("Menu");
        foreach (Vista v in Enum.GetValues(typeof(Vista)))
        {
            if (v == Vista.Nada) continue;
            zonas[v] = v == Vista.Musica ? musica : El<Border>("Zona" + v);
            paneles[v] = El<Border>("Panel" + v);
            zonas[v].MouseEnter += (o, e) => encimaDesde = DateTime.Now;
            zonas[v].MouseLeftButtonUp += (o, e) => encimaDesde = DateTime.MinValue; // con un clic sale sin esperar
        }
        isla = El<Border>("Isla");
        foreach (var i in new[] { "IconoBluetooth", "IconoRed", "IconoVolumen" }) Aero.Ilustrar(El<TextBlock>(i), AnchoBluetooth, false);
        foreach (var i in new[] { "IconoMesa", "Campana" }) Aero.Ilustrar(El<TextBlock>(i), 22, false);
        Aero.Ilustrar(sinCaratula, 0, false);
        Aero.Ilustrar(El<TextBlock>("Sol"), 0, false);
        El<Border>("Avisos").Background = Aero.Pincel("OrbeRojo", Pila.Rojo);
        Aero.Ilustrar(El<TextBlock>("IslaIcono"), 26, true);
        zonas[Vista.Bateria].Child = pila;
        zonas[Vista.Equipo].Child = anillos;
        El<Border>("AnillosGrandes").Child = anillosGrandes;
        El<Button>("Tareas").Click += (o, e) => AbrirWindows("taskmgr.exe");
        Action alEscritorio = () =>
        {
            var tipo = Type.GetTypeFromProgID("Shell.Application");
            object shell = Activator.CreateInstance(tipo);
            tipo.InvokeMember("ToggleDesktop", BindingFlags.InvokeMethod, null, shell, null);
            Marshal.ReleaseComObject(shell);
        };
        El<Border>("Escritorio").MouseLeftButtonUp += (o, e) => alEscritorio();
        espejo.Escritorio += alEscritorio;
        El<Button>("Otro").Click += (o, e) => OtroReproductor();
        El<Border>("PilaGrande").Child = pilaGrande;
        musica.ContextMenu = menu;
        barras = new[] { El<StackPanel>("BarrasMini"), El<StackPanel>("Barras") };
        foreach (var grupo in barras)
            for (int i = 0; i < 5; i++)
                grupo.Children.Add(new Border { Width = 2.5, Height = 3, CornerRadius = new CornerRadius(1.25), Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Center });

        foreach (var b in new[] { anterior, El<Button>("AnteriorMini") }) b.Click += (o, e) => Orden(s => s.TrySkipPreviousAsync().Esperar());
        foreach (var b in new[] { siguiente, El<Button>("SiguienteMini") }) b.Click += (o, e) => Orden(s => s.TrySkipNextAsync().Esperar());
        pausa.Click += Pausar;
        pausaMini.Click += Pausar;
        progreso.PreviewMouseLeftButtonUp += (o, e) =>
        {
            long t = TimeSpan.FromSeconds(progreso.Value).Ticks;
            Orden(s => s.TryChangePlaybackPositionAsync(t).Esperar());
        };
        El<Button>("Atras").Click += (o, e) => Saltar(-10);
        El<Button>("Adelante").Click += (o, e) => Saltar(30);
        foreach (var b in volumenes.Concat(new[] { progreso, El<Slider>("Brillo") })) Arrastrable(b);
        musica.MouseDown += (o, e) => { if (e.ChangedButton == MouseButton.Middle) Pausar(o, e); };
        foreach (var v in volumenes)
            v.ValueChanged += (o, e) => { if (!sincronizando) { PonerVolumen(e.NewValue); LeerVolumen(); } };
        foreach (var b in new[] { silencio, silencioSistema })
            b.Click += (o, e) => { Audio.Usar(v => { bool m; v.GetMute(out m); v.SetMute(!m, Guid.Empty); }); LeerVolumen(); };
        foreach (var b in new[] { musica, sistema, paneles[Vista.Musica], paneles[Vista.Sonido] })
            b.MouseWheel += (o, e) => { LeerVolumen(); PonerVolumen(volumenes[0].Value + (e.Delta > 0 ? 2 : -2)); LeerVolumen(); };
        musica.MouseEnter += (o, e) => musica.Background = new SolidColorBrush(Tono.Velo(0x1C));
        musica.MouseLeave += (o, e) => musica.Background = new SolidColorBrush(Tono.Velo(1));

        caratula.MouseLeftButtonUp += (o, e) => { Poner(Vista.Nada); Aplicacion.Abrir("Appid: " + origen); };
        El<Button>("Wifi").Click += (o, e) => CambiarRadio(RadioKind.WiFi);
        El<Button>("Bluetooth").Click += (o, e) => CambiarRadio(RadioKind.Bluetooth);
        // Para meter contraseñas o emparejar aparatos, mejor las ventanas de Windows
        El<Button>("CambiarRed").Click += (o, e) => AbrirWindows("ms-availablenetworks:");
        El<Button>("CambiarBluetooth").Click += (o, e) => CambiarRadio(RadioKind.Bluetooth);
        foreach (var a in new[] { "Aparatos", "AparatosBluetooth" }) El<Button>(a).Click += (o, e) => AbrirWindows("ms-settings:bluetooth");
        // Windows no deja cambiar estos tres desde otro programa: se abre su ajuste
        El<Button>("LuzNocturna").Click += (o, e) => AbrirWindows("ms-settings:nightlight");
        El<Button>("Mezclador").Click += (o, e) => AbrirWindows("ms-settings:apps-volume");
        El<Button>("NoMolestar").Click += (o, e) => AbrirWindows("ms-settings:notifications");
        foreach (var m in Energia.Modos) { var modo = m; El<Button>(modo.Key).Click += (o, e) => { Energia.PonerModo(modo.Value); LeerEnergia(); }; }
        El<Button>("Aleatorio").Click += (o, e) => Orden(s => s.TryChangeShuffleActiveAsync(s.GetPlaybackInfo().IsShuffleActive != true).Esperar());
        El<Button>("Repetir").Click += (o, e) => Orden(s => s.TryChangeAutoRepeatModeAsync(OtraRepeticion(s.GetPlaybackInfo().AutoRepeatMode ?? Repeticion.None)).Esperar());
        El<Button>("Avisar80").Click += (o, e) => { avisar80 = !avisar80; Registry.SetValue(ClaveNotch, "Avisar80", avisar80 ? 1 : 0); LeerEnergia(); };
        El<Button>("Ahorrar").Click += (o, e) => { Energia.AhorrarSiempre(!Energia.AhorraSiempre()); LeerEnergia(); };
        El<Button>("Microfono").Click += (o, e) => CambiarMicrofono();
        El<Button>("BorrarAvisos").Click += (o, e) => Borrar(idsAvisos);
        El<Slider>("Brillo").ValueChanged += (o, e) => { if (!sincBrillo) PonerBrillo((int)e.NewValue); };
        El<Button>("Estudiar").Click += (o, e) => { if (finEstudio != null && !descansando) ApuntarEstudio((Estudio - (finEstudio.Value - DateTime.Now)).TotalMinutes); PintarEstudiado(); finEstudio = finEstudio == null ? DateTime.Now + Estudio : (DateTime?)null; descansando = false; LeerReloj(); };
        // En marcha no se cambia: lo que se apunta como estudiado sale de esos minutos
        El<TextBlock>("Estudio").MouseLeftButtonUp += (o, e) => { if (finEstudio != null) return; tramo = (tramo + 1) % 3; Registry.SetValue(ClaveNotch, "EstudioLargo", tramo); LeerReloj(); };
        El<Button>("MesAnterior").Click += (o, e) => { mesVisto--; PintarMes(); };
        El<Button>("MesSiguiente").Click += (o, e) => { mesVisto++; PintarMes(); };

        menu.Opened += (o, e) => Win32.SetForegroundWindow(ventana); // si no, el menú no se cierra al hacer clic fuera
        Application.Current.Exit += (o, e) => Win32.CartelDeWindows(true);
        El<MenuItem>("Cerrar").Click += (o, e) => Application.Current.Shutdown();
        El<MenuItem>("Ajustes").Click += (o, e) => AbrirAjustes();

        // Los paneles van en otra ventana: Windows copia la ventana entera en cada fotograma, y así las barritas solo mueven la tira de abajo
        var fondo = new Grid();
        foreach (var p in paneles.Values) { ((Grid)p.Parent).Children.Remove(p); fondo.Children.Add(p); }
        winPaneles = new Window
        {
            Title = "Notch paneles", Width = win.Width, Height = 700, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = null,
            Topmost = true, ShowInTaskbar = false, ShowActivated = false, FontFamily = win.FontFamily, Foreground = win.Foreground, Resources = win.Resources, Content = fondo
        };
        ventana = new WindowInteropHelper(win).EnsureHandle();
        ventanaPaneles = new WindowInteropHelper(winPaneles).EnsureHandle();
        // No roba el foco al hacer clic ni sale en Alt+Tab
        foreach (var h in new[] { ventana, ventanaPaneles }) Win32.SetWindowLong(h, -20, Win32.GetWindowLong(h, -20) | 0x08000000 | 0x80);

        // Lee al momento cuando se abre o cierra algo, y cada pocos segundos por si acaso
        espejo.Cambio += () => { Enganchar(); despierta.Set(); };
        new Thread(() =>
        {
            int fallos = 0;
            Action leer = () =>
            {
                if (oculta) return;
                var b = Barra.Leer();
                // Un fallo suelto no significa nada: se quita lo nuestro si falla tres veces seguidas
                fallos = b == null ? fallos + 1 : 0;
                if (b != null || fallos > 2) barra = b;
                win.Dispatcher.BeginInvoke(new Action(PintarIconos));
            };
            while (true)
            {
                leer();
                if (!despierta.WaitOne(fallos > 0 ? 500 : 4000)) continue;
                // Windows tarda un poco en mover los iconos: se lee al principio y otra vez cuando han parado
                Thread.Sleep(80);
                leer();
                Thread.Sleep(350);
            }
        }) { IsBackground = true }.Start();
        // Al cambiar de ventana es cuando la barra de Windows se adelanta: medio segundo vigilando muy seguido
        int quedan = 0;
        var vigia = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(10) };
        Action subir = () => { Enganchar(); espejo.Subir(); };
        vigia.Tick += (o, e) => { subir(); if (--quedan <= 0) vigia.Stop(); };
        alCambiarVentana = (a, b, c, d, e, f, g) => { oculta = false; subir(); quedan = 50; vigia.Start(); };
        Win32.SetWinEventHook(3, 3, IntPtr.Zero, alCambiarVentana, 0, 0, 0); // otra ventana delante
        Win32.SetWinEventHook(0x16, 0x17, IntPtr.Zero, alCambiarVentana, 0, 0, 0); // minimizar y restaurar, como al ir al escritorio y volver
        El<Border>("Escritorio").MouseLeftButtonDown += (o, e) => { quedan = 80; vigia.Start(); };

        Win32.BajarBarra();
        PrepararExtras();
        EscucharSonido();
        SystemEvents.DisplaySettingsChanged += (o, e) => win.Dispatcher.BeginInvoke(new Action(CambioPantalla));
        Windows.Networking.Connectivity.NetworkInformation.NetworkStatusChanged += o => win.Dispatcher.BeginInvoke(new Action(PintarRed));

        var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        reloj.Tick += (o, e) => { try { Tic(); } catch (Exception x) { Apuntar(x); } tic++; }; // si se escapa un fallo, WPF no vuelve a poner en marcha el reloj y la barra se queda parada
        reloj.Start();

        // Para ver un panel sin tocar el ratón: Notch.exe --ver musica | bluetooth | red | sonido | bateria | calendario | avisos | equipo | claude
        if (ver != null && Enum.TryParse(ver, true, out vistaForzada)) abiertoHasta = DateTime.Now.AddSeconds(8);
    }

    void Tic()
    {
        if (oculta)
        {
            // Una mirada por segundo y nada más, salvo el temporizador y los recordatorios
            if (tic % 10 != 0) return;
            oculta = Win32.PantallaCompleta();
            if (oculta) { if (finEstudio != null) LeerReloj(); MirarRecordatorios(); return; }
        }
        if (tic % (animar || vista == Vista.Musica ? 5 : 10) == 0) LeerMusica();
        TicExtras();
        if (tic % 5 == 0) LeerAvion();
        if (tic % 10 == 0) { LeerReloj(); Colocar(); Win32.CartelDeWindows(!win.IsVisible || libre < 150); }
        if (tic % 80 == 10) { pila.Brillar(); pilaGrande.Brillar(); }
        if (tic % 100 == 0) LeerVolumen(); // por si se escapa algún aviso
        if (tic % 50 == 0) PintarFondo();
        if (tic % 600 == 0) { PintarRed(); LeerBluetooth(); } // por si se escapa algún aviso
        if (tic % (animar ? 30 : 100) == 0) LeerAvisos();
        if (tic % (vista == Vista.Equipo ? 20 : animar ? 30 : 100) == 0) LeerEquipo();

        if (!Win32.IsWindow(ventana)) { Reiniciar(); return; } // al caerse el Explorador se lleva las ventanas enganchadas a su barra
        Enganchar();
        bool ver = barra != null && !barra.SeOculta && !(oculta = Win32.PantallaCompleta());
        if (ver && !win.IsVisible) { visto = true; Colocar(); win.Show(); winPaneles.Show(); }
        else if (!ver && !visto && !oculta && tic > 300) { visto = true; ContarPorQueNoSale(); }
        else if (!ver && win.IsVisible) { Poner(Vista.Nada); win.Hide(); winPaneles.Hide(); Win32.CartelDeWindows(true); }
        espejo.Mostrar(ver && iconosPropios);
        if (!ver) return;
        if (islaQue != "" && DateTime.Now > islaHasta && !isla.IsMouseOver) QuitarIsla();
        MoverBarras();

        var ahora = DateTime.Now;
        Vista quiere = zonas.FirstOrDefault(z => z.Value.IsMouseOver).Key;
        bool esperado = (ahora - encimaDesde).TotalMilliseconds > 250;
        bool dentro = paneles.Values.Any(p => p.IsMouseOver) || (vista != Vista.Nada && Mouse.Captured != null) || Escribiendo;
        if (menu.IsOpen) Poner(Vista.Nada);
        else if (quiere != Vista.Nada && esperado) { abiertoHasta = ahora.AddMilliseconds(300); Poner(quiere); }
        else if (dentro) abiertoHasta = ahora.AddMilliseconds(300);
        else if (ahora > abiertoHasta) Poner(Vista.Nada);
        else if (vistaForzada != Vista.Nada) { Poner(vistaForzada); vistaForzada = Vista.Nada; }
    }

    bool visto; // ya ha salido, o ya se ha contado por qué no

    // Si no puede ponerse encima de la barra, quien lo acaba de abrir no vería nada ni tendría dónde cerrarlo
    void ContarPorQueNoSale()
    {
        string porque = barra != null ? Idioma.Tr("Windows esconde sola su barra de tareas, y Notch necesita que esté fija. Se cambia en Configuración, Personalización, Barra de tareas.")
            : Idioma.Tr("Notch no reconoce la barra de tareas de este PC. Necesita la de Windows 11, sin otros programas que la cambien.");
        Task.Run(() =>
        {
            if (MessageBox.Show(porque + "\n\n" + Idioma.Tr("¿Cerrar Notch? Si no, saldrá en cuanto pueda."), "Notch", MessageBoxButton.YesNo) == MessageBoxResult.Yes) win.Dispatcher.BeginInvoke(new Action(Application.Current.Shutdown));
        });
    }

    void Enganchar() { Win32.Enganchar(ventana); Win32.Enganchar(ventanaPaneles); }

    // Al enchufar un proyector o cambiar la resolución. Windows no le cuenta la escala nueva a un programa ya abierto: hay que volver a abrirlo
    void CambioPantalla()
    {
        if (Win32.AltoReal() != Win32.GetSystemMetrics(1)) { Reiniciar(); return; }
        sistema.Background = null;
        oculta = false;
        despierta.Set();
    }

    void Reiniciar(bool conAjustes = false)
    {
        Process.Start(Exe, "--reinicio" + (conAjustes ? " --ajustes" : "") + (finEstudio == null ? "" : " --estudio " + finEstudio.Value.Ticks + " " + descansando));
        Environment.Exit(0);
    }

    // Encaja cada trozo en su hueco de la barra de tareas
    void Colocar()
    {
        var b = barra;
        if (b == null) return;
        double f = SystemParameters.PrimaryScreenHeight / Win32.GetSystemMetrics(1);
        win.Left = b.Fin * f - win.Width;
        win.Top = b.Abajo * f - win.Height;
        winPaneles.Left = win.Left;
        winPaneles.Top = b.Abajo * f - winPaneles.Height;
        double alto = (b.Abajo - b.Arriba) * f;

        sistema.Visibility = Visibility.Visible;
        sistema.Height = alto - 3 * f;
        sistema.Width = (b.Fin - b.Sistema) * f;
        if (sistema.Background == null) PintarFondo();
        Apretar();

        // Hasta los iconos de la izquierda o hasta donde llega nuestra ventana, lo que esté antes
        libre = Math.Min((b.Bandeja - b.Iconos) * f - 16, win.Width - (b.Fin - b.Bandeja) * f - 8);
        // Si no hay sitio para todo, manda la música
        double hueco = libre > 40 && !(hayMusica && libre > 120 && libre <= 160) ? 40 : 0;
        var equipo = zonas[Vista.Equipo];
        equipo.Visibility = hueco > 0 ? Visibility.Visible : Visibility.Collapsed;
        equipo.Height = alto - 8;
        equipo.Margin = new Thickness(0, 0, (b.Fin - b.Bandeja) * f + 2, 4);
        libre -= hueco;
        // Lo de Claude es lo primero que se quita si la música se queda estrecha
        double deClaude = hayLimites && hueco > 0 && libre - 100 > (hayMusica ? 200 : 0) ? 100 : 0;
        var claude = zonas[Vista.Claude];
        claude.Visibility = deClaude > 0 ? Visibility.Visible : Visibility.Collapsed;
        claude.Height = alto - 8;
        claude.Margin = new Thickness(0, 0, (b.Fin - b.Bandeja) * f + 4 + hueco, 4);
        libre -= deClaude;
        hueco += deClaude;
        double deMesa = conMesa && hueco > 0 && libre - 34 > (hayMusica ? 160 : 0) ? 34 : 0;
        var mesa = zonas[Vista.Mesa];
        mesa.Visibility = deMesa > 0 ? Visibility.Visible : Visibility.Collapsed;
        mesa.Height = alto - 8;
        mesa.Margin = new Thickness(0, 0, (b.Fin - b.Bandeja) * f + 4 + hueco, 4);
        libre -= deMesa;
        hueco += deMesa;
        musica.Visibility = hayMusica && libre > 120 ? Visibility.Visible : Visibility.Collapsed;
        musica.MaxWidth = Math.Max(0, libre);
        musica.Height = alto - 8;
        musica.Margin = isla.Margin = new Thickness(0, 0, (b.Fin - b.Bandeja) * f + 6 + hueco, 4);
        isla.Height = musica.Height;
    }

    // El hueco es el que deja Windows, y lo nuestro puede ocupar más o menos: se juntan o se separan los iconos.
    // Si no, se cortaría el de la red contra la flecha o quedaría un hueco entre los dos
    void Apretar()
    {
        var fila = ((StackPanel)sistema.Child).Children.OfType<Border>().ToList();
        var bt = zonas[Vista.Bluetooth];
        var otras = fila.Where(z => z != bt && z.Name != "Escritorio" && z.Visibility == Visibility.Visible).ToList();
        double contenido = otras.Sum(z => z.Child.DesiredSize.Width + z.Margin.Left + z.Margin.Right), sitio = sistema.Width - El<Border>("Escritorio").Width;
        double borde = Borde(contenido, sitio, otras.Count), conBluetooth = Borde(contenido + AnchoBluetooth, sitio, otras.Count + 1);
        bool cabe = bluetooth != null && conBluetooth >= 3;
        if (cabe) borde = conBluetooth;
        bt.Visibility = cabe ? Visibility.Visible : Visibility.Collapsed;
        if (borde != bt.Padding.Left) foreach (var z in otras.Concat(new[] { bt })) z.Padding = new Thickness(borde, 0, borde, 0);
    }

    // Lo que se deja a cada lado de un icono: 8 si cabe, y lo justo si no
    static double Borde(double contenido, double sitio, int cuantas)
    {
        return Math.Max(0, Math.Min(8, Math.Floor((sitio - contenido) / cuantas) / 2));
    }

    void PintarIconos()
    {
        var b = barra;
        if (b == null || !iconosPropios) return;
        espejo.Pintar(b, SystemParameters.PrimaryScreenHeight / Win32.GetSystemMetrics(1), conAvisos);
    }

    // La música deja su sitio un par de segundos para contar algo. Solo gasta mientras se mueve
    bool Avisar(string que, string icono, string texto, string detalle, int nivel, string valor, double segundos, Action accion = null)
    {
        // Si está abierto el panel donde ya se ve eso mismo, sobra
        if (!win.IsVisible || libre < 150 || vista == Vista.Musica || (vista == Vista.Sonido && que == "volumen") || (vista == Vista.Bateria && que == "brillo")) return false;
        if (islaQue == "recordatorio" && que != islaQue) return false; // que no lo tape una canción nueva: solo sale una vez
        islaQue = que;
        islaAccion = accion;
        isla.IsHitTestVisible = accion != null; // sin nada que pulsar, los clics van a la música
        islaHasta = DateTime.Now.AddSeconds(segundos);
        El<Border>("IslaImagen").Visibility = icono == null ? Visibility.Visible : Visibility.Collapsed;
        El<Border>("IslaImagen").Background = caratulaMini.Background;
        El<TextBlock>("IslaIcono").Visibility = icono != null ? Visibility.Visible : Visibility.Collapsed;
        El<TextBlock>("IslaIcono").Text = icono ?? "";
        Escribir("IslaTitulo", texto);
        Escribir("IslaDetalle", detalle);
        Escribir("IslaValor", valor);
        El<Border>("IslaVacio").Visibility = nivel < 0 ? Visibility.Collapsed : Visibility.Visible;
        El<Border>("IslaNivel").Width = 130 * Math.Max(0, nivel) / 100.0;

        var dentro = El<StackPanel>("IslaDentro");
        dentro.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Estirar(Math.Min(Math.Min(libre, 300), dentro.DesiredSize.Width), true);
        return true;
    }

    void Escribir(string donde, string texto)
    {
        var t = El<TextBlock>(donde);
        t.Text = texto ?? "";
        t.Visibility = string.IsNullOrEmpty(texto) ? Visibility.Collapsed : Visibility.Visible;
    }

    void Estirar(double ancho, bool si)
    {
        double de = isla.Opacity > 0 ? isla.ActualWidth : 46;
        var a = new DoubleAnimation(de, ancho, TimeSpan.FromMilliseconds(si ? 380 : 200)) { EasingFunction = si ? (EasingFunctionBase)new BackEase { Amplitude = 0.35 } : new QuinticEase() };
        isla.BeginAnimation(FrameworkElement.WidthProperty, a);
        isla.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(si ? 1 : 0, TimeSpan.FromMilliseconds(si ? 120 : 200)));
        musica.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(si ? 0 : 1, TimeSpan.FromMilliseconds(si ? 120 : 260)));
    }

    void QuitarIsla()
    {
        if (islaQue == "") return;
        islaQue = "";
        islaAccion = null;
        isla.IsHitTestVisible = false;
        Estirar(46, false);
    }

    // Windows avisa cuando cambia el volumen o la salida: no hace falta preguntar cada poco
    void EscucharSonido()
    {
        Audio.Escuchar(() => win.Dispatcher.BeginInvoke(new Action(CambioVolumen)));
        MediaDevice.DefaultAudioRenderDeviceChanged += (o, e) =>
        {
            if (e.Role == AudioDeviceRole.Default) win.Dispatcher.BeginInvoke(new Action(() => CambioSalida(e.Id)));
        };
        Task.Run(() =>
        {
            brilloAntes = Pantalla.Brillo();
            Pantalla.Escuchar(b => win.Dispatcher.BeginInvoke(new Action(() => CambioBrillo(b))));
        });
    }

    void CambioVolumen()
    {
        int antes = volumenAntes;
        LeerVolumen();
        // Al conectar unos cascos también cambia el volumen, y ahí interesa más el nombre
        if (antes == volumenAntes || antes == -1 || islaQue == "salida") return;
        Win32.CartelDeWindows(!win.IsVisible || libre < 150);
        bool mudo = volumenAntes >= 1000;
        Avisar("volumen", El<TextBlock>("IconoVolumen").Text, null, null, mudo ? 0 : volumenAntes, mudo ? Idioma.Tr("Mudo") : volumenAntes.ToString(), 1.6);
    }

    int brilloAntes = -1;

    void CambioBrillo(int b)
    {
        int antes = brilloAntes;
        // Con el brillo automático cambia de poco en poco y no hay que contarlo; las teclas van de 10 en 10
        if (antes != -1 && Math.Abs(b - antes) < 5) return;
        brilloAntes = b;
        if (antes != -1 && islaQue != "cargador" && islaQue != "ahorro") Avisar("brillo", "\uE706", null, null, b, b.ToString(), 1.6);
    }

    int avionAntes = -1;

    // Windows lo apunta aquí al pulsar la tecla: 1 puesto, 0 quitado
    void LeerAvion()
    {
        int avion = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\RadioManagement\SystemRadioState", "", 0) as int? ?? 0;
        if (avion == avionAntes) return;
        if (avionAntes != -1) Avisar("avion", "\uE709", Idioma.Tr("Modo avión"), avion == 1 ? Idioma.Tr("Activado") : Idioma.Tr("Desactivado"), -1, null, 2.8);
        avionAntes = avion;
    }

    async void CambioSalida(string id)
    {
        Audio.Escuchar(() => win.Dispatcher.BeginInvoke(new Action(CambioVolumen)));
        LeerVolumen();
        if (string.IsNullOrEmpty(id)) return;
        try
        {
            var aparato = await DeviceInformation.CreateFromIdAsync(id).Esperar();
            string carga = CargaDe(aparato.Name, await Cargas());
            if (id == MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default)) // si no, ya ha cambiado otra vez
                Avisar("salida", "\uE7F6", aparato.Name, Idioma.Tr("Suena por aquí"), -1, carga, 2.8);
        }
        catch (Exception) { } // se ha desconectado mientras se leía
    }

    // Copia el color de la barra a los dos lados, porque cambia con el fondo de pantalla
    async void PintarFondo()
    {
        var b = barra;
        if (b == null) return;
        PintarIconos();
        var lados = await Task.Run(() => Win32.Colores(b.Arriba + 2, new[] { b.Sistema + 1, b.Fin - 2 }));
        if (lados == null) return;
        Color izq = lados[0], der = lados[1];
        Aclarar((izq.R * 3 + izq.G * 6 + izq.B) / 10 > 150);
        var antes = sistema.Background as LinearGradientBrush;
        if (antes != null && antes.GradientStops[0].Color == izq && antes.GradientStops[1].Color == der) return;
        sistema.Background = new LinearGradientBrush(izq, der, 0);
    }

    // Con el tema claro de Windows la barra es clara y lo blanco no se leería
    void Aclarar(bool claro)
    {
        if (claro == Tono.Claro) return;
        Tono.Claro = claro;
        win.Foreground = Tono.Tinta;
        win.Resources["Tinta"] = Tono.Tinta;
        win.Resources["TintaSuave"] = Tono.Suave;
        El<Border>("Isla").SetValue(TextElement.ForegroundProperty, Brushes.White); // la isla siempre es oscura
        pila.Aclarar();
        LeerReloj();
        PintarIconos();
    }

    void Poner(Vista v)
    {
        if (v == vista) return;
        if (v != Vista.Nada) QuitarIsla();
        vista = v;
        if (v == Vista.Nada) { mesVisto = 0; PintarMes(); }
        if (v == Vista.Avisos) LeerAvisos();
        if (v == Vista.Calendario) { PintarEstudiado(); PintarCitas(); if (DateTime.Now - agendaLeida > TimeSpan.FromMinutes(5)) LeerAgenda(false); }
        if (v == Vista.Equipo) { PintarUsb(); cierres.Clear(); LeerEquipo(); anillosGrandes.Llenar(); }
        if (v == Vista.Bluetooth) LeerBluetooth();
        if (v == Vista.Red) { LeerRed(); EmpezarVelocidad(); }
        if (v == Vista.Sonido) { LeerSalidas(); LeerMicrofono(); LeerAplicaciones(); }
        if (v == Vista.Bateria) { LeerEnergia(); LeerSalud(); }
        if (v == Vista.Musica) BuscarLetra();
        if (v == Vista.Mesa) PintarMesa();
        if (v == Vista.Bateria || v == Vista.Equipo) LeerBrillo();
        if (v == Vista.Bateria) { pilaGrande.Llenar(); LeerReloj(); }
        foreach (var p in paneles)
        {
            if (p.Key == v)
            {
                // Centrado sobre su icono, sin salirse por ningún lado
                var z = zonas[v];
                double centro = z.TranslatePoint(new Point(z.ActualWidth / 2, 0), win).X;
                p.Value.Margin = new Thickness(0, 0, Math.Max(4, Math.Min(win.Width - p.Value.Width - 4, win.Width - centro - p.Value.Width / 2)), 56);
            }
            Ver(p.Value, p.Key == v);
        }
    }

    // Sube desde la barra pasándose un pelín, como un muelle
    static void Ver(Border panel, bool si)
    {
        if (panel.IsHitTestVisible == si) return;
        panel.IsHitTestVisible = si;
        var sube = panel.RenderTransform as TranslateTransform;
        if (sube == null || sube.IsFrozen) panel.RenderTransform = sube = new TranslateTransform(0, 30);
        var curva = si ? (EasingFunctionBase)new BackEase { Amplitude = 0.4 } : new QuinticEase();
        sube.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(si ? 0 : 30, TimeSpan.FromMilliseconds(si ? 320 : 160)) { EasingFunction = curva });
        panel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(si ? 1 : 0, TimeSpan.FromMilliseconds(si ? 160 : 120)));
    }

    // Siguen el volumen de lo que suena. El reparto entre barras es al azar, con las del centro más altas
    void MoverBarras()
    {
        // Sin cable no están: ni se miden ni se pintan
        foreach (var b in barras) if ((b.Visibility == Visibility.Visible) != animar) b.Visibility = animar ? Visibility.Visible : Visibility.Collapsed;
        if (!animar) return;
        bool suena = sonando && musica.IsVisible && islaQue == "";
        double nivel = suena ? Audio.Nivel() : 0;
        pico = Math.Max(0.05, Math.Max(nivel, pico * 0.99)); // para que también se muevan con la música baja
        double[] forma = { 0.55, 0.85, 1, 0.8, 0.5 };
        for (int g = 0; g < barras.Length; g++)
        {
            if (g == 1 && vista != Vista.Musica) continue;
            for (int i = 0; i < forma.Length; i++)
            {
                var b = (Border)barras[g].Children[i];
                double alto = 3 + Math.Round(15 * Math.Pow(nivel / pico, 1.5) * forma[i] * (0.45 + 0.55 * azar.NextDouble()));
                var tinta = g == 0 && Tono.Claro ? Tono.Tinta : color; // los colores de la carátula están aclarados para leerse sobre negro
                if (b.Background != tinta) b.Background = tinta;
                if (alto == b.Height) continue;
                b.Height = alto; // a saltos de una décima: animarlo gasta el doble y apenas se nota
            }
        }
    }

    void AbrirWindows(string que)
    {
        abiertoHasta = DateTime.MinValue;
        Poner(Vista.Nada);
        Process.Start(que);
    }

    static readonly Brush Encendido = Aero.Pincel("Encendido", Color.FromRgb(0x0A, 0x84, 0xFF)), Apagado = Aero.Pincel("Apagado", Color.FromRgb(0x2A, 0x30, 0x38));

    async void LeerRed()
    {
        try
        {
            var red = Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile();
            El<TextBlock>("NombreRed").Text = red == null ? Idioma.Tr("Sin conexión") : red.ProfileName;
            El<TextBlock>("EstadoRed").Text = red == null ? Idioma.Tr("No hay ninguna red") : (red.IsWlanConnectionProfile ? Idioma.Tr("Conectado por wifi") : red.NetworkAdapter != null && red.NetworkAdapter.IanaInterfaceType == 6 ? Idioma.Tr("Conectado por cable") : Idioma.Tr("Conectado")) + (HayInternet(red) ? "" : Idioma.Tr(", sin internet"));
            if (await Task.Run(() => NetworkInterface.GetAllNetworkInterfaces().Any(n => n.OperationalStatus == OperationalStatus.Up && EsVpn(n.NetworkInterfaceType, n.Description)))) El<TextBlock>("EstadoRed").Text += Idioma.Tr(", con VPN");
            var radios = await Radio.GetRadiosAsync().Esperar();
            PintarRadio(El<Button>("Wifi"), radios.FirstOrDefault(x => x.Kind == RadioKind.WiFi));
            PintarRadio(El<Button>("Bluetooth"), radios.FirstOrDefault(x => x.Kind == RadioKind.Bluetooth));
        }
        catch (Exception) { } // la red está cambiando: se vuelve a leer al abrir
    }

    // Las de Windows salen como PPP; las demás ponen su propio adaptador y se conocen por el nombre
    static bool EsVpn(NetworkInterfaceType tipo, string nombre)
    {
        return tipo == NetworkInterfaceType.Ppp || Regex.IsMatch(nombre, "vpn|wireguard|wintun|tap-windows|tailscale|nordlynx|zerotier|cloudflare warp|anyconnect|fortinet|globalprotect|pangp", RegexOptions.IgnoreCase);
    }

    static void PintarRadio(Button b, Radio radio)
    {
        b.IsEnabled = radio != null;
        b.Background = radio != null && radio.State == RadioState.On ? Encendido : Apagado;
    }

    async void CambiarRadio(RadioKind cual)
    {
        try
        {
            if (await Radio.RequestAccessAsync().Esperar() != RadioAccessStatus.Allowed) { AbrirWindows("ms-settings:network"); return; }
            var radio = (await Radio.GetRadiosAsync().Esperar()).FirstOrDefault(x => x.Kind == cual);
            if (radio != null) await radio.SetStateAsync(radio.State == RadioState.On ? RadioState.Off : RadioState.On).Esperar();
        }
        catch (Exception) { } // no ha dejado cambiarlo: LeerRed pinta cómo está de verdad
        LeerRed();
    }

    bool saludLeida;

    // Cambia en meses: basta una vez. La capacidad de fábrica solo la da bien el informe de powercfg
    async void LeerSalud()
    {
        if (saludLeida) return;
        saludLeida = true;
        try { Escribir("SaludBateria", await Task.Run(() => Salud(InformeBateria()))); }
        catch (Exception) { } // sin informe no sale nada
    }

    static string InformeBateria()
    {
        string ruta = Path.GetTempFileName();
        try
        {
            using (var p = Process.Start(new ProcessStartInfo("powercfg", "/batteryreport /xml /output \"" + ruta + "\"") { UseShellExecute = false, CreateNoWindow = true }))
                if (!p.WaitForExit(20000)) { p.Kill(); p.WaitForExit(); }
            return File.ReadAllText(ruta);
        }
        finally { File.Delete(ruta); } // lleva el nombre del PC y cómo se ha usado
    }

    static string Salud(string informe)
    {
        Func<string, double> dato = n => { var m = System.Text.RegularExpressions.Regex.Match(informe, "<" + n + ">(\\d+)</"); return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0; };
        double nueva = dato("DesignCapacity"), ahora = dato("FullChargeCapacity"), ciclos = dato("CycleCount");
        if (nueva == 0 || ahora == 0) return "";
        return Idioma.Tr("Salud ") + Math.Min(100, Math.Round(ahora * 100 / nueva)) + " %" + (ciclos > 0 ? ", " + ciclos + Idioma.Tr(" ciclos") : "");
    }

    void LeerEnergia()
    {
        var modo = Energia.Modo();
        Ver("FilaModo", modo != null);
        foreach (var m in Energia.Modos) El<Button>(m.Key).Background = m.Value == modo ? Encendido : Apagado;
        El<Button>("Avisar80").Background = avisar80 ? Encendido : Apagado;
        El<Button>("Ahorrar").Background = Energia.AhorraSiempre() ? Encendido : Apagado;
    }

    void LeerMicrofono()
    {
        bool hay = false, mudo = false;
        Audio.Usar(v => { v.GetMute(out mudo); hay = true; }, 1);
        Ver("Microfono", hay);
        El<Button>("Microfono").Content = mudo ? Idioma.Tr("Micrófono silenciado") : Idioma.Tr("Micrófono activado");
        El<Button>("Microfono").Background = mudo ? Apagado : Encendido;
    }

    void Ver(string que, bool si) { El<FrameworkElement>(que).Visibility = si ? Visibility.Visible : Visibility.Collapsed; }

    async void LeerSalidas()
    {
        try
        {
            var aparatos = await DeviceInformation.FindAllAsync(DeviceClass.AudioRender).Esperar();
            string actual = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default);
            var lista = El<StackPanel>("Salidas");
            lista.Children.Clear();
            foreach (var a in aparatos.Where(a => a.IsEnabled))
            {
                string id = IdAudio(a.Id);
                bool puesto = a.Id == actual;
                var fila = new Button { Content = a.Name, Style = (Style)win.FindResource("Fila"), Background = puesto ? Encendido : Apagado, Margin = new Thickness(0, 2, 0, 2) };
                fila.Click += (o, e) => { Audio.Elegir(id); LeerSalidas(); LeerVolumen(); };
                lista.Children.Add(fila);
            }
            var cargas = await Cargas();
            foreach (Button fila in lista.Children)
            {
                string nombre = (string)fila.Content, carga = CargaDe(nombre, cargas);
                if (carga != null && !nombre.EndsWith("%")) fila.Content = nombre + "   " + carga;
            }
        }
        catch (Exception) { } // se ha desconectado uno mientras se leía
    }

    const string ClaveCarga = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

    // La batería de los aparatos Bluetooth que la dicen. Viene en su parte de manos libres: "Anker soundcore Q31i Hands-Free AG"
    static async Task<Dictionary<string, int>> Cargas()
    {
        var cargas = new Dictionary<string, int>();
        var todos = await DeviceInformation.FindAllAsync("System.Devices.DeviceInstanceId:~<\"BTHENUM\"", new[] { ClaveCarga }, DeviceInformationKind.Device).Esperar();
        foreach (var d in todos)
        {
            object v;
            if (d.Properties.TryGetValue(ClaveCarga, out v) && v is byte) cargas[Regex.Replace(d.Name, " Hands-Free.*", "")] = (byte)v;
        }
        return cargas;
    }

    static string CargaDe(string salida, Dictionary<string, int> cargas)
    {
        return cargas.Where(c => salida.Contains(c.Key)).Select(c => c.Value + " %").FirstOrDefault();
    }

    // De \\?\SWD#MMDEVAPI#{0.0.0.00000000}.{...}#{...} interesa lo del medio
    static string IdAudio(string id) { return id.Split('#')[2]; }

    // Sin batería no hay panel de batería, que es donde está lo de la pantalla
    void PantallaAlEquipo()
    {
        var equipo = (StackPanel)paneles[Vista.Equipo].Child;
        foreach (var que in new FrameworkElement[] { El<StackPanel>("FilaBrillo"), El<Button>("Encendida"), El<Button>("LuzNocturna") })
        {
            if (que.Parent == equipo) return;
            ((StackPanel)que.Parent).Children.Remove(que);
            equipo.Children.Insert(equipo.Children.IndexOf(El<Button>("Recortar")), que);
        }
    }

    async void LeerBrillo()
    {
        int b = await Task.Run(() => Pantalla.Brillo());
        El<StackPanel>("FilaBrillo").Visibility = b < 0 ? Visibility.Collapsed : Visibility.Visible;
        if (b < 0) return;
        sincBrillo = true;
        El<Slider>("Brillo").Value = b;
        sincBrillo = false;
    }

    // Cambiarlo tarda un poco: mientras se arrastra solo se manda el último valor
    async void PonerBrillo(int b)
    {
        brilloPedido = b;
        if (mandandoBrillo) return;
        mandandoBrillo = true;
        int mandado;
        try { do { mandado = brilloPedido; int m = mandado; await Task.Run(() => Pantalla.Poner(m)); } while (mandado != brilloPedido); }
        finally { mandandoBrillo = false; }
    }

    // Se mueve pulsando en cualquier sitio, no solo en la bolita, que mide 10
    static void Arrastrable(Slider barrita)
    {
        barrita.PreviewMouseLeftButtonDown += (o, e) => { barrita.CaptureMouse(); Deslizar(barrita, e); e.Handled = true; };
        barrita.PreviewMouseMove += (o, e) => { if (barrita.IsMouseCaptured) Deslizar(barrita, e); };
        barrita.PreviewMouseLeftButtonUp += (o, e) => barrita.ReleaseMouseCapture();
    }

    static void Deslizar(Slider s, MouseEventArgs e)
    {
        double parte = (e.GetPosition(s).X - 5) / Math.Max(1, s.ActualWidth - 10);
        s.Value = s.Minimum + (s.Maximum - s.Minimum) * Math.Max(0, Math.Min(1, parte));
    }

    void Pausar(object o, RoutedEventArgs e)
    {
        PintarPausa(!sonando); // sin esperar a que conteste el reproductor
        Orden(s => s.TryTogglePlayPauseAsync().Esperar());
    }

    void PintarPausa(bool suena) { pausa.Content = pausaMini.Content = suena ? "\uE769" : "\uE768"; }

    static void PonerVolumen(double v) { Audio.Usar(a => a.SetMasterVolumeLevelScalar((float)(Math.Max(0, Math.Min(100, v)) / 100), Guid.Empty)); }

    bool avisado80, avisar80 = (int)(Registry.GetValue(ClaveNotch, "Avisar80", 0) ?? 0) == 1;

    void LeerReloj()
    {
        var ahora = DateTime.Now;
        El<TextBlock>("Hora").Text = El<TextBlock>("HoraMini").Text = ahora.ToString("H:mm", Es);
        El<TextBlock>("DiaSemana").Text = Mayuscula(ahora.ToString("dddd", Es));
        El<TextBlock>("Fecha").Text = ahora.ToString(Idioma.Tr("d 'de' MMMM"), Es);
        PintarEstudio(ahora);
        PintarMes();

        Win32.Energia e;
        bool hay = Win32.GetSystemPowerStatus(out e) && (e.Bateria & 128) == 0 && e.Porcentaje <= 100; // el sobremesa no tiene
        bool antes = enchufado, antesAhorro = ahorro;
        enchufado = e.Corriente != 0;
        ahorro = e.Ahorro == 1;
        animar = enchufado && !ahorro;
        if (ahorro != antesAhorro)
        {
            repintarHasta = tic + 50; // Windows quita o pone la transparencia de su barra poco a poco: hay que seguirle el color
            if (tic > 20) Avisar("ahorro", "\uE83F", Idioma.Tr("Ahorro de energía"), ahorro ? Idioma.Tr("Activado") : Idioma.Tr("Desactivado"), -1, null, 2.8);
        }
        if (tic < repintarHasta) PintarFondo();
        zonas[Vista.Bateria].Visibility = hay ? Visibility.Visible : Visibility.Collapsed;
        if (e.Bateria == 128) PantallaAlEquipo(); // no tiene; con 255 es que no se sabe
        if (hay)
        {
            bool corriente = e.Corriente == 1, carga = corriente && (e.Bateria & 8) != 0 && e.Porcentaje < 100; // Windows la para cerca del 100 % o si hay un límite puesto
            if (tic > 20 && antes != enchufado) // en los primeros segundos no ha cambiado nada: es que se acaba de leer
                Avisar("cargador", corriente ? "\uE945" : "\uE83F", carga ? Idioma.Tr("Cargando") : corriente ? Idioma.Tr("Enchufado") : Idioma.Tr("Con batería"), !corriente && e.Queda > 0 ? Idioma.Tr("Quedan ") + Duracion(e.Queda) : null, -1, e.Porcentaje + " %", 2.8);
            if (!carga || e.Porcentaje < 80) avisado80 = false;
            else if (avisar80 && !avisado80) avisado80 = Avisar("carga80", "\uE83F", Idioma.Tr("Ya está al 80 %"), Idioma.Tr("Puedes desenchufarlo"), -1, null, 8);
            pila.Pintar(e.Porcentaje, corriente, ahorro, carga && animar); // llena, se para
            pilaGrande.Pintar(e.Porcentaje, corriente, ahorro, carga && animar && vista == Vista.Bateria);
            El<TextBlock>("Porcentaje").Text = e.Porcentaje + " %";
            El<TextBlock>("EstadoBateria").Text = e.Corriente == 1 ? (e.Porcentaje == 100 ? Idioma.Tr("Cargada") : carga ? Idioma.Tr("Cargando") : Idioma.Tr("Enchufado, sin cargar")) : e.Queda > 0 ? Idioma.Tr("Quedan ") + Duracion(e.Queda) : Idioma.Tr("Con batería");
            if (ahorro) El<TextBlock>("EstadoBateria").Text += Idioma.Tr(", ahorrando energía");
        }
    }

    // 0: 25 y 5 minutos. 1: 50 y 10. 2: cronómetro, que por dentro es un tramo de 12 horas contado al revés
    // ponytail: si el PC se suspende con el cronómetro en marcha, ese rato también cuenta
    int tramo = (int)(Registry.GetValue(ClaveNotch, "EstudioLargo", 0) ?? 0);
    TimeSpan Estudio { get { return TimeSpan.FromMinutes(tramo == 2 ? 720 : tramo == 1 ? 50 : 25); } }
    TimeSpan Descanso { get { return TimeSpan.FromMinutes(tramo == 1 ? 10 : 5); } }
    DateTime? finEstudio; // null si está parado
    bool descansando, avisarEstudio;

    // La cuenta atrás sale donde la fecha, para no ocupar más sitio
    void PintarEstudio(DateTime ahora)
    {
        if (finEstudio != null && ahora >= finEstudio)
        {
            if (ahora - finEstudio > TimeSpan.FromMinutes(5)) finEstudio = null; // el portátil ha estado suspendido
            else
            {
                if (!descansando) { ApuntarEstudio(Estudio.TotalMinutes); PintarEstudiado(); }
                descansando = !descansando;
                finEstudio = ahora + (descansando ? Descanso : Estudio);
                System.Media.SystemSounds.Asterisk.Play();
                avisarEstudio = true;
            }
        }
        // A pantalla completa solo suena: se cuenta al volver
        if (avisarEstudio && (finEstudio == null || Avisar("estudio", "\uE916", descansando ? Idioma.Tr("A descansar") : Idioma.Tr("A estudiar"), (descansando ? Descanso : Estudio).Minutes + Idioma.Tr(" minutos"), -1, null, 6))) avisarEstudio = false;
        var mini = El<TextBlock>("FechaMini");
        bool va = finEstudio != null;
        bool crono = tramo == 2 && !descansando;
        double segundos = va ? Math.Ceiling((finEstudio.Value - ahora).TotalSeconds) : 0;
        string queda = va ? Tiempo(crono ? Estudio.TotalSeconds - segundos : segundos) : "";
        mini.Text = va ? queda : ahora.ToString("ddd d MMM", Es).Replace(".", "");
        mini.Foreground = !va ? Tono.Suave : descansando ? Pila.Cargando : Tono.Tinta; // solo la cuenta: con más texto no cabe el wifi
        El<TextBlock>("Estudio").Text = crono ? (va ? Idioma.Tr("Estudiando, llevas ") + queda : Idioma.Tr("Cronómetro")) : !va ? Estudio.Minutes + Idioma.Tr(" min y ") + Descanso.Minutes + Idioma.Tr(" de descanso") : (descansando ? Idioma.Tr("Descansando, quedan ") : Idioma.Tr("Estudiando, quedan ")) + queda;
        El<Button>("Estudiar").Content = va ? Idioma.Tr("Parar") : Idioma.Tr("Empezar");
    }

    static string Duracion(int segundos)
    {
        int h = segundos / 3600, m = segundos / 60 % 60;
        return h == 0 ? m + " min" : h + " h " + m + " min";
    }

    async void PintarRed()
    {
        try { El<TextBlock>("IconoRed").Text = await Task.Run(() => IconoRed()); }
        catch (Exception) { } // está cambiando: avisará otra vez
    }

    static bool HayInternet(Windows.Networking.Connectivity.ConnectionProfile red)
    {
        return red.GetNetworkConnectivityLevel() == Windows.Networking.Connectivity.NetworkConnectivityLevel.InternetAccess;
    }

    static string IconoRed()
    {
        var red = Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile();
        if (red != null && !HayInternet(red)) return "\uEB5E";
        var activas = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0).ToList();
        if (activas.Count == 0) return "\uEB5E";
        return activas.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) ? "\uE701" : "\uE839";
    }

    async void LeerAvisos()
    {
        if (DateTime.Now - leyendoAvisos < Paciencia) return;
        leyendoAvisos = DateTime.Now;
        try
        {
            var oyente = UserNotificationListener.Current;
            if (oyente.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed) { avisosLeidos = null; sinPermiso = true; PintarAvisos(new string[0][]); return; }
            sinPermiso = false;
            var todos = await oyente.GetNotificationsAsync(NotificationKinds.Toast).Esperar();
            // Casi siempre son las mismas, y leerlas enteras es caro
            string clave = DateTime.Today.Ticks + " " + string.Join(" ", todos.Select(n => n.Id));
            if (clave == avisosLeidos) return;
            conAvisos = new HashSet<string>(todos.Select(IdAplicacion));
            PintarIconos();
            foreach (var n in todos) await LeerIcono(n);
            PintarAvisos(todos.OrderByDescending(n => n.CreationTime).Select(Resumen).ToArray());
            avisosLeidos = clave;
        }
        catch (Exception) { avisosLeidos = null; PintarAvisos(new string[0][]); } // sin servicio de notificaciones
        finally { leyendoAvisos = DateTime.MinValue; }
    }

    string avisosLeidos;
    readonly Dictionary<string, ImageSource> iconosAvisos = new Dictionary<string, ImageSource>();

    // Una vez por programa. El logo que da la notificación es el segundo plato: suele traer margen, pero vale para las del móvil y las de Windows
    async Task LeerIcono(UserNotification n)
    {
        string id = IdAplicacion(n);
        if (iconosAvisos.ContainsKey(id)) return;
        ImageSource img = null;
        try
        {
            if (id != "") img = await Task.Run(() => Aplicacion.Icono(id.Substring(7), id, 64));
            if (img == null) img = await LeerImagen(n.AppInfo.DisplayInfo.GetLogo(new Windows.Foundation.Size(64, 64)));
        }
        catch (Exception) { } // sin logo: sale la campana
        iconosAvisos[id] = img;
    }

    static string IdAplicacion(UserNotification n)
    {
        try { return "Appid: " + n.AppInfo.AppUserModelId; } catch (Exception) { return ""; }
    }

    static string[] Resumen(UserNotification n)
    {
        string app = "", linea1 = "", linea2 = "";
        try { app = n.AppInfo.DisplayInfo.DisplayName; } catch (Exception) { } // programas ya desinstalados
        try
        {
            var textos = n.Notification.Visual.GetBinding("ToastGeneric").GetTextElements().Select(t => t.Text).ToList();
            linea1 = textos.FirstOrDefault() ?? "";
            linea2 = string.Join(" ", textos.Skip(1)).Replace("\n", " ");
        }
        catch (Exception) { } // notificación sin texto
        var hora = n.CreationTime.LocalDateTime;
        return new[] { app, linea1, linea2, hora.ToString(hora.Date == DateTime.Today ? "H:mm" : "d MMM", Es), n.Id.ToString(), IdAplicacion(n) };
    }

    uint[] idsAvisos = new uint[0];
    string[][] ultimosAvisos = new string[0][];
    readonly HashSet<string> desplegados = new HashSet<string>();

    // De una en una: ClearNotifications solo funciona en aplicaciones de la tienda
    void Borrar(uint[] ids)
    {
        foreach (var id in ids)
            try { UserNotificationListener.Current.RemoveNotification(id); } catch (Exception) { } // ya no estaba
        LeerAvisos();
    }

    bool sinPermiso; // Windows no deja ver las notificaciones hasta que se le dice que sí

    async void PedirPermiso()
    {
        try
        {
            if (await UserNotificationListener.Current.RequestAccessAsync().Esperar() != UserNotificationListenerAccessStatus.Allowed) AbrirWindows("ms-settings:privacy-notifications");
        }
        catch (Exception) { AbrirWindows("ms-settings:privacy-notifications"); }
        LeerAvisos();
    }

    void PintarAvisos(string[][] avisos)
    {
        string clave = string.Join("\n", avisos.Select(a => string.Join("|", a)));
        if (clave == avisosPintados) return;
        avisosPintados = clave;
        idsAvisos = avisos.Select(a => uint.Parse(a[4])).ToArray();
        El<TextBlock>("Campana").Visibility = avisos.Length > 0 ? Visibility.Hidden : Visibility.Visible;
        El<Button>("BorrarAvisos").Visibility = avisos.Length > 0 ? Visibility.Visible : Visibility.Hidden;
        El<Border>("Avisos").Visibility = avisos.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        El<TextBlock>("NumAvisos").Text = avisos.Length > 9 ? "9+" : avisos.Length.ToString();

        ultimosAvisos = avisos;
        var lista = El<StackPanel>("ListaAvisos");
        lista.Children.Clear();
        if (avisos.Length == 0 && sinPermiso)
        {
            var pedir = new Button { Content = Idioma.Tr("Dejar que vea las notificaciones"), Style = (Style)win.FindResource("Fila"), Background = Apagado, Margin = new Thickness(0, 2, 8, 2) };
            pedir.Click += (o, e) => PedirPermiso();
            lista.Children.Add(pedir);
        }
        else if (avisos.Length == 0) lista.Children.Add(new TextBlock { Text = Idioma.Tr("No hay nada nuevo"), FontSize = 12, Foreground = Gris, Margin = new Thickness(8, 4, 0, 2) });
        // Juntas las del mismo programa, con la más reciente a la vista
        foreach (var grupo in avisos.GroupBy(a => a[5] + a[0]))
        {
            string cual = grupo.Key;
            int cuantas = grupo.Count();
            bool abierto = cuantas > 1 && desplegados.Contains(cual);
            if (cuantas > 1)
            {
                var cabecera = new Button { Style = (Style)win.FindResource("Texto"), Content = grupo.First()[0] + " · " + (abierto ? Idioma.Tr("ver menos") : Idioma.Tr("ver las ") + cuantas), FontSize = 11, Foreground = Gris, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(35, 4, 0, -4) };
                cabecera.Click += (o, e) => Desplegar(cual);
                lista.Children.Add(cabecera);
            }
            foreach (var a in grupo.Take(abierto ? 20 : 1)) lista.Children.Add(FilaAviso(a, cuantas > 1, abierto, a == grupo.First()));
        }
    }

    static readonly Brush Gris = new SolidColorBrush(Color.FromRgb(0xA6, 0xA6, 0xA6));

    void Desplegar(string cual)
    {
        if (!desplegados.Remove(cual)) desplegados.Add(cual);
        avisosPintados = null;
        PintarAvisos(ultimosAvisos);
    }

    // Al pulsarla abre el programa del que viene, como las de Windows
    Border FilaAviso(string[] a, bool enGrupo, bool entera, bool conIcono)
    {
        uint id = uint.Parse(a[4]);
        var arriba = new DockPanel();
        var hora = new TextBlock { Text = a[3], FontSize = 11, Foreground = Gris, Margin = new Thickness(8, 0, 4, 0) };
        DockPanel.SetDock(hora, Dock.Right);
        var quitar = new Button { Content = "\uE711", FontSize = 9, Width = 20, Height = 20, ToolTip = Idioma.Tr("Borrar") };
        quitar.Click += (o, e) => Borrar(new[] { id });
        System.Windows.Automation.AutomationProperties.SetName(quitar, Idioma.Tr("Borrar ") + a[1]);
        DockPanel.SetDock(quitar, Dock.Right);
        arriba.Children.Add(quitar);
        arriba.Children.Add(hora);
        arriba.Children.Add(new TextBlock { Text = string.Join(" · ", a.Skip(enGrupo ? 1 : 0).Take(enGrupo ? 1 : 2).Where(t => t != "")), FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var dentro = new StackPanel();
        dentro.Children.Add(arriba);
        if (a[2] != "") dentro.Children.Add(new TextBlock { Text = a[2], FontSize = 12, Foreground = Gris, Margin = new Thickness(0, 0, 4, 0), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = entera ? 160 : 50 });
        // En un grupo abierto el icono va solo en la primera, y las demás dejan el hueco
        var todo = new DockPanel();
        var hueco = new Border { Width = 24, Height = 24, Margin = new Thickness(0, 3, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        if (conIcono) hueco.Child = DibujoAviso(a[5]);
        todo.Children.Add(hueco);
        todo.Children.Add(dentro);
        var fila = new Border { Style = (Style)win.FindResource("Zona"), Margin = new Thickness(0, 2, 0, 0), Padding = new Thickness(8, 4, 4, 5), Child = todo };
        fila.MouseLeftButtonUp += (o, e) =>
        {
            abiertoHasta = DateTime.MinValue;
            Poner(Vista.Nada);
            Aplicacion.Abrir(a[5]);
            Borrar(new[] { id });
        };
        return fila;
    }

    FrameworkElement DibujoAviso(string id)
    {
        ImageSource img;
        if (iconosAvisos.TryGetValue(id, out img) && img != null) return Imagen(img);
        return new ContentControl { Content = "\uEA8F", ContentTemplate = Aero.Plantilla(), FontSize = 17, Foreground = Gris, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    static Image Imagen(ImageSource img)
    {
        var i = new Image { Source = img };
        RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
        return i;
    }

    bool leyendoProgramas;

    // En la barra solo se repinta si algo cambia un 5 %. El disco y los programas, solo con el panel abierto
    async void LeerEquipo()
    {
        double cpu = Equipo.Procesador(), total, usada;
        Equipo.Memoria(out total, out usada);
        anillos.Poner(cpu, usada / total);
        if (vista != Vista.Equipo) return;

        var disco = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
        double lleno = 1 - (double)disco.TotalFreeSpace / disco.TotalSize;
        anillosGrandes.Poner(cpu, usada / total, lleno);
        El<TextBlock>("ProcesadorValor").Text = cpu.ToString("P0", Es);
        El<TextBlock>("MemoriaValor").Text = (usada / total).ToString("P0", Es);
        El<TextBlock>("MemoriaDetalle").Text = Equipo.Gigas(usada) + Idioma.Tr(" de ") + Equipo.Gigas(total);
        El<TextBlock>("DiscoValor").Text = lleno.ToString("P0", Es);
        El<TextBlock>("DiscoDetalle").Text = Equipo.Gigas(disco.TotalFreeSpace) + Idioma.Tr(" libres");

        if (leyendoProgramas) return;
        leyendoProgramas = true;
        try
        {
            programas = await Task.Run(() => Equipo.Programas(5));
            // Con el ratón encima no se mueven: se podría pulsar el que no es
            if (!El<StackPanel>("Programas").IsMouseOver) PintarProgramas();
        }
        finally { leyendoProgramas = false; }
    }

    List<Equipo.Programa> programas = new List<Equipo.Programa>();
    readonly Dictionary<string, string> cierres = new Dictionary<string, string>(); // lo que pone el botón de cada programa, si no es la X

    void PintarProgramas()
    {
        var filas = El<StackPanel>("Programas");
        filas.Children.Clear();
        foreach (var uno in programas)
        {
            var p = uno;
            var fila = new DockPanel { Height = 28 };
            string paso;
            if (!cierres.TryGetValue(p.Proceso, out paso)) paso = "";
            var cerrar = new Button { Height = 22, Margin = new Thickness(6, 0, 0, 0) };
            if (paso == "") { cerrar.Content = "\uE711"; cerrar.FontSize = 9; cerrar.Width = 22; }
            else { cerrar.Style = (Style)win.FindResource("Texto"); cerrar.Content = Idioma.Tr(paso); cerrar.FontSize = 12; cerrar.Foreground = new SolidColorBrush(Pila.Rojo); }
            cerrar.ToolTip = paso == "Forzar" ? Idioma.Tr("No se ha cerrado solo. Si lo fuerzas se pierde lo que no esté guardado") : Idioma.Tr("Cerrar ") + p.Nombre;
            System.Windows.Automation.AutomationProperties.SetName(cerrar, (paso == "Forzar" ? Idioma.Tr("Forzar el cierre de ") : Idioma.Tr("Cerrar ")) + p.Nombre);
            cerrar.Visibility = p.SePuedeCerrar ? Visibility.Visible : Visibility.Hidden;
            cerrar.IsEnabled = paso != "Cerrando";
            cerrar.Click += (o, e) => Cerrar(p.Proceso, paso);
            DockPanel.SetDock(cerrar, Dock.Right);
            fila.Children.Add(cerrar);
            var cuanto = new TextBlock { Text = Equipo.Gigas(p.Bytes), FontSize = 12, Foreground = Gris, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(cuanto, Dock.Right);
            fila.Children.Add(cuanto);
            fila.Children.Add(new Border { Width = 18, Height = 18, Margin = new Thickness(0, 0, 10, 0), Child = p.Icono == null ? null : Imagen(p.Icono) });
            fila.Children.Add(new TextBlock { Text = p.Nombre, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            filas.Children.Add(fila);
        }
    }

    // X, luego "Cerrar" para confirmar y, si el programa sigue ahí, "Forzar"
    async void Cerrar(string proceso, string paso)
    {
        if (paso == "") { cierres.Clear(); cierres[proceso] = "Cerrar"; PintarProgramas(); return; }
        cierres[proceso] = "Cerrando";
        PintarProgramas();
        bool cerrado = await Task.Run(() =>
        {
            if (paso != "Forzar") return Equipo.Cerrar(proceso);
            Equipo.Forzar(proceso);
            return true;
        });
        cierres.Remove(proceso);
        if (cerrado) programas.RemoveAll(p => p.Proceso == proceso);
        else if (vista == Vista.Equipo) cierres[proceso] = "Forzar";
        PintarProgramas();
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
        foreach (char d in Idioma.Tr("LMXJVSD")) dias.Children.Add(Casilla(d.ToString(), apagado, false));
        for (int i = Hueco(mes); i > 0; i--) dias.Children.Add(new Border());
        var ocupados = new HashSet<DateTime>(citas.Select(c => c.Inicio.Date));
        for (var d = mes; d.Month == mes.Month; d = d.AddDays(1))
            dias.Children.Add(Casilla(d.Day.ToString(), ocupados.Contains(d) && d != hoy ? Ocupado : Hueco(d) > 4 && d != hoy ? apagado : Brushes.White, d == hoy));
    }

    static readonly Brush Ocupado = new SolidColorBrush(Color.FromRgb(0x5E, 0xB0, 0xFF)); // los días con alguna cita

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

    void Saltar(double segundos)
    {
        long t = TimeSpan.FromSeconds(Math.Max(0, Math.Min(progreso.Maximum - 1, progreso.Value + segundos))).Ticks;
        Orden(s => s.TryChangePlaybackPositionAsync(t).Esperar());
    }

    async void Orden(Func<Sesion, Task<bool>> accion)
    {
        if (sesion == null) return;
        try { await accion(sesion); } catch (Exception) { } // el reproductor se acaba de cerrar: LeerMusica lo detecta
    }

    static readonly Brush ColorPuesto = new SolidColorBrush(Color.FromRgb(0x64, 0xD2, 0xFF));

    // Solo salen si el reproductor los deja cambiar. En los vídeos largos ese sitio es de los saltos
    void PintarModos(Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackInfo info)
    {
        var repite = info.AutoRepeatMode ?? Repeticion.None;
        bool largo = El<Button>("Atras").Visibility == Visibility.Visible;
        Ver("Aleatorio", !largo && info.Controls.IsShuffleEnabled);
        Ver("Repetir", !largo && info.Controls.IsRepeatEnabled);
        El<Button>("Aleatorio").Foreground = info.IsShuffleActive == true ? ColorPuesto : Brushes.White;
        var b = El<Button>("Repetir");
        b.Foreground = repite == Repeticion.None ? Brushes.White : ColorPuesto;
        b.Content = repite == Repeticion.Track ? "\uE8ED" : "\uE8EE";
        b.ToolTip = repite == Repeticion.Track ? Idioma.Tr("Se repite esta") : repite == Repeticion.List ? Idioma.Tr("Se repite la lista") : Idioma.Tr("Repetir");
    }

    static Repeticion OtraRepeticion(Repeticion r) { return r == Repeticion.None ? Repeticion.List : r == Repeticion.List ? Repeticion.Track : Repeticion.None; }

    // Entre canción y canción el navegador desaparece un par de segundos: no hay que tomarlo como que se acabó la música
    void SinMusica()
    {
        if (DateTime.Now - ultimaSesion < TimeSpan.FromSeconds(5)) return;
        hayMusica = sonando = false;
        cancion = "";
    }

    string elegido; // el reproductor, si se ha cambiado a mano
    DateTime elegidoVale;

    void OtroReproductor()
    {
        if (gestor == null || sesion == null) return;
        try
        {
            var ids = gestor.GetSessions().Select(s => s.SourceAppUserModelId).Distinct().ToList();
            elegido = ids[(ids.IndexOf(sesion.SourceAppUserModelId) + 1) % ids.Count];
            elegidoVale = DateTime.Now.AddMinutes(1);
            ultimaVezSonando = DateTime.Now; // aunque esté en pausa, que se vea
        }
        catch (Exception) { return; } // se acaba de cerrar
        LeerMusica();
    }

    async void LeerMusica()
    {
        if (DateTime.Now - leyendo < Paciencia) return;
        leyendo = DateTime.Now;
        try
        {
            if (gestor == null) gestor = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().Esperar();
            // La que está sonando manda; si no suena ninguna, la última que usó Windows
            var todas = gestor.GetSessions();
            var suenan = todas.Where(s => s.GetPlaybackInfo().PlaybackStatus == Estado.Playing).ToList();
            // Si se ha elegido una a mano, esa, hasta que se cierre o lleve un minuto parada mientras suena otra
            var elegida = todas.FirstOrDefault(s => s.SourceAppUserModelId == elegido);
            if (elegida == null || suenan.Count == 0 || suenan.Contains(elegida)) elegidoVale = DateTime.Now.AddMinutes(1);
            if (elegida == null || DateTime.Now > elegidoVale) { elegido = null; elegida = null; }
            sesion = elegida ?? suenan.FirstOrDefault() ?? gestor.GetCurrentSession();
            Ver("Otro", todas.Select(s => s.SourceAppUserModelId).Distinct().Count() > 1);
            if (sesion == null) { SinMusica(); return; }

            var info = sesion.GetPlaybackInfo();
            sonando = info.PlaybackStatus == Estado.Playing;
            if (sonando) ultimaVezSonando = DateTime.Now;

            var datos = await sesion.TryGetMediaPropertiesAsync().Esperar();
            if (string.IsNullOrEmpty(datos.Title)) { SinMusica(); return; }
            ultimaSesion = DateTime.Now;
            PonerOrigen(sesion.SourceAppUserModelId);
            hayMusica = DateTime.Now - ultimaVezSonando < MaxEnPausa;

            string nueva = datos.Title + "|" + datos.Artist;
            if (nueva != cancion)
            {
                bool otra = cancion != "" && sonando;
                cancion = nueva;
                letra = null;
                cancionDesde = DateTime.Now;
                titulo.Text = datos.Title;
                artista.Text = datos.Artist;
                PonerCaratula(null);
                intentosCaratula = 6; // la carátula suele llegar un poco después que el título
                if (otra) Avisar("cancion", null, datos.Title, datos.Artist, -1, null, 3);
            }
            if (intentosCaratula > 0)
            {
                intentosCaratula--;
                if (datos.Thumbnail != null) PonerCaratula(await LeerImagen(datos.Thumbnail));
            }

            PintarPausa(sonando);
            El<Button>("AnteriorMini").IsEnabled = anterior.IsEnabled = info.Controls.IsPreviousEnabled;
            El<Button>("SiguienteMini").IsEnabled = siguiente.IsEnabled = info.Controls.IsNextEnabled;
            progreso.IsHitTestVisible = info.Controls.IsPlaybackPositionEnabled;
            PintarModos(info);
            caratulaMini.Opacity = tituloMini.Opacity = sonando ? 1 : 0.5;

            var t = sesion.GetTimelineProperties();
            double fin = (t.EndTime - t.StartTime).TotalSeconds;
            filaProgreso.Visibility = fin > 0 ? Visibility.Visible : Visibility.Hidden;
            foreach (var b in new[] { "Atras", "Adelante" }) Ver(b, fin > 720 && info.Controls.IsPlaybackPositionEnabled); // en una canción estorban
            double ancho = fin > 0 ? Math.Round(Math.Max(0, musica.ActualWidth - 14) * Posicion((t.Position - t.StartTime).TotalSeconds, t.LastUpdatedTime, DateTimeOffset.Now, sonando, info.PlaybackRate ?? 1, fin) / fin) : 0;
            if (linea.Width != ancho) linea.Width = ancho; // solo si avanza un punto: cada cambio repinta la tira entera
            var tinta = Tono.Claro ? Tono.Tinta : color;
            if (linea.Background != tinta) linea.Background = tinta;
            if (fin > 0)
            {
                if (!progreso.IsMouseCaptured)
                {
                    progreso.Maximum = fin;
                    progreso.Value = Posicion((t.Position - t.StartTime).TotalSeconds, t.LastUpdatedTime, DateTimeOffset.Now, sonando, info.PlaybackRate ?? 1, fin);
                }
                llevas.Text = Tiempo(progreso.Value);
                total.Text = Tiempo(fin);
                if (vista == Vista.Musica || letraBarra && sonando) BuscarLetra();
                if (vista == Vista.Musica) PintarLetra();
            }
            bool conLetra = letraBarra && sonando && fin > 0 && letra != null && letra.Count > 0;
            PintarMini(conLetra ? VersoDe(letra, progreso.Value + 0.3) : null, conLetra);
        }
        catch (Exception) { sesion = null; gestor = null; SinMusica(); } // se cerró el reproductor o el servicio de Windows: se empieza de cero en medio segundo
        finally { leyendo = DateTime.MinValue; }
    }

    class Verso { public double Cuando; public string Texto; }
    DateTime cancionDesde;
    List<Verso> letra; // null: sin buscar todavía. Vacía: no la tiene
    static readonly System.Net.Http.HttpClient web = CrearWeb();

    static System.Net.Http.HttpClient CrearWeb()
    {
        System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
        return new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 2000000, BaseAddress = new Uri("https://lrclib.net/api/") };
    }

    // Solo al abrir el panel de música y una vez por canción. Se manda el título y el artista, nada más
    async void BuscarLetra()
    {
        // Recién cambiada, el reproductor aún da la duración de la anterior
        if (letra != null || cancion == "" || (DateTime.Now - cancionDesde).TotalSeconds < 2) return;
        // Solo canciones: que no salga a internet el título de cualquier vídeo que se vea en el navegador
        if (artista.Text == "" || filaProgreso.Visibility != Visibility.Visible || progreso.Maximum < 30 || progreso.Maximum > 720) return;
        letra = new List<Verso>();
        PintarLetra();
        string cual = cancion;
        double dura = progreso.Maximum;
        try
        {
            string limpio = Regex.Replace(titulo.Text, @"\s*[\(\[].*", ""), primero = Regex.Split(artista.Text, @"\s*(?:,|&| y | feat| ft|•)", RegexOptions.IgnoreCase)[0];
            if (limpio == "") limpio = titulo.Text;
            string texto = await web.GetStringAsync("search?track_name=" + Uri.EscapeDataString(limpio) + "&artist_name=" + Uri.EscapeDataString(primero));
            var versos = await Task.Run(() => ElegirLetra(texto, dura));
            if (cual != cancion) return; // ya suena otra
            letra = versos;
            PintarLetra();
        }
        catch (Exception) { if (cual == cancion) { letra = null; cancionDesde = DateTime.Now.AddSeconds(20); } } // sin internet o el servicio no contesta: otro intento en un rato
    }

    // La que tenga tiempos y dure lo mismo: si no, iría descuadrada
    static List<Verso> ElegirLetra(string json, double dura)
    {
        var mejor = Windows.Data.Json.JsonArray.Parse(json).Select(v => v.GetObject())
            .Where(o => o.GetNamedValue("syncedLyrics").ValueType == Windows.Data.Json.JsonValueType.String && o.GetNamedValue("duration").ValueType == Windows.Data.Json.JsonValueType.Number)
            .OrderBy(o => Math.Abs(o.GetNamedNumber("duration") - dura)).FirstOrDefault();
        return mejor == null || Math.Abs(mejor.GetNamedNumber("duration") - dura) > 4 ? new List<Verso>() : Versos(mejor.GetNamedString("syncedLyrics"));
    }

    static List<Verso> Versos(string lrc)
    {
        return Regex.Matches(lrc, @"^\[(\d+):(\d+(?:\.\d+)?)\][ ]*([^\r\n]*)", RegexOptions.Multiline).Cast<Match>()
            .Select(m => new Verso { Cuando = int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), Texto = m.Groups[3].Value }).ToList();
    }

    void PintarLetra()
    {
        bool hay = letra != null && letra.Count > 0;
        El<StackPanel>("Letra").Visibility = hay ? Visibility.Visible : Visibility.Collapsed;
        if (!hay) return;
        int i = letra.FindLastIndex(v => v.Cuando <= progreso.Value + 0.3); // se mira dos veces por segundo: un pelín adelantada
        Func<int, string> verso = k => k < 0 || k >= letra.Count ? " " : letra[k].Texto == "" ? "♪" : letra[k].Texto;
        El<TextBlock>("LetraAntes").Text = verso(i - 1);
        El<TextBlock>("LetraAhora").Text = verso(i);
        El<TextBlock>("LetraAhora").Foreground = color;
        El<TextBlock>("LetraLuego").Text = verso(i + 1);
    }

    bool letraBarra = Puesto("LetraBarra");

    // El título se queda y lo que se canta va debajo. Entre versos vuelve el artista
    void PintarMini(string verso, bool fijo)
    {
        musica.MinWidth = fijo ? Math.Max(0, Math.Min(libre, 426)) : 0; // si no, la carátula se mueve con cada verso
        tituloMini.MaxWidth = artistaMini.MaxWidth = fijo ? 250 : 160;
        tituloMini.Text = titulo.Text;
        string debajo = verso ?? artista.Text;
        artistaMini.Visibility = debajo == "" ? Visibility.Collapsed : Visibility.Visible;
        if (artistaMini.Text == debajo) return;
        artistaMini.Text = debajo;
        artistaMini.SetResourceReference(TextBlock.ForegroundProperty, verso == null ? "TintaSuave" : "Tinta");
    }

    static bool PruebaVerso()
    {
        var v = Versos("[00:10.00] Uno\n[00:20.00]\n[00:30.00] Dos");
        return VersoDe(v, 5) == null && VersoDe(v, 12) == "Uno" && VersoDe(v, 25) == null && VersoDe(v, 99) == "Dos" && VersoDe(null, 5) == null;
    }

    static string VersoDe(List<Verso> versos, double segundo)
    {
        var v = versos == null ? null : versos.LastOrDefault(x => x.Cuando <= segundo);
        return v == null || v.Texto.Trim() == "" ? null : v.Texto;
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

    // El icono del programa que suena, en la esquina de la carátula. Si Windows no lo da, no sale
    async void PonerOrigen(string id)
    {
        if (id == origen) return;
        origen = id;
        El<Image>("Origen").Source = El<Image>("OrigenMini").Source = null;
        var img = await Task.Run(() => Aplicacion.Icono(id, id, 64));
        if (id == origen) El<Image>("Origen").Source = El<Image>("OrigenMini").Source = img;
    }

    void PonerCaratula(ImageSource img)
    {
        Brush fondo = img == null ? (Brush)new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A)) : new ImageBrush(img) { Stretch = Stretch.UniformToFill };
        caratula.Background = caratulaMini.Background = fondo;
        if (islaQue == "cancion") El<Border>("IslaImagen").Background = fondo;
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
        bool hay = false;
        Audio.Usar(v =>
        {
            float n; bool m;
            v.GetMasterVolumeLevelScalar(out n); v.GetMute(out m);
            hay = true;
            volumenAntes = (int)Math.Round(n * 100) + (m ? 1000 : 0);
            sincronizando = true;
            try { foreach (var x in volumenes) { if (!x.IsMouseCaptured) x.Value = Math.Round(n * 100); x.Opacity = m ? 0.4 : 1; } }
            finally { sincronizando = false; }
            string icono = m ? "\uE74F" : n < 0.01 ? "\uE992" : n < 0.34 ? "\uE993" : n < 0.67 ? "\uE994" : "\uE995";
            silencio.Content = silencioSistema.Content = icono;
            El<TextBlock>("IconoVolumen").Text = icono;
            El<TextBlock>("PorcentajeVolumen").Text = m ? Idioma.Tr("Silenciado") : Math.Round(n * 100) + " %";
        });
        if (hay) return;
        El<TextBlock>("IconoVolumen").Text = "\uE74F";
        El<TextBlock>("PorcentajeVolumen").Text = Idioma.Tr("Sin salida");
    }

    static int Prueba()
    {
        Idioma.Ingles = false; // los casos están escritos en español
        var a = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        bool bien = Posicion(10, a, a.AddSeconds(5), true, 1, 100) == 15
            && Posicion(10, a, a.AddSeconds(5), false, 1, 100) == 10
            && Posicion(98, a, a.AddSeconds(5), true, 1, 100) == 100
            && Posicion(10, new DateTimeOffset(1601, 1, 1, 0, 0, 0, TimeSpan.Zero), a, true, 1, 100) == 10
            && Iconos.Ventanas("Brave: 2 ventanas en ejecución anclado") == 2 && Iconos.Ventanas("Terminal - 2 ventanas en ejecución y 1 grupo") == 2 && Iconos.Ventanas("Terminal-1 ventana en ejecución y 1 grupo") == 1 && Iconos.Ventanas("WhatsApp anclado") == 0 && Iconos.Ventanas("Brave - 2 running windows pinned") == 2 && Iconos.Ventanas("File Explorer pinned") == 0 && Iconos.Ventanas("Nota: 3 cosas: 1 ventana en ejecución") == 1
            && IdAudio(@"\\?\SWD#MMDEVAPI#{0.0.0.00000000}.{ab}#{cd}") == "{0.0.0.00000000}.{ab}" && Duracion(12000) == "3 h 20 min" && Duracion(300) == "5 min"
            && Tiempo(65) == "1:05" && Tiempo(3661) == "1:01:01"
            && Versos("[ar:X]\n[00:12.50] Uno\r\n[01:02.00]\n").Select(v => v.Cuando + v.Texto).SequenceEqual(new[] { 12.5 + "Uno", 62 + "" })
            && Equipo.Parte(25, 100) == 0.75 && !Equipo.SePuede("svchost", Environment.SystemDirectory + "\\svchost.exe") && !Equipo.SePuede("Notch", "C:\\x\\Notch.exe") && Equipo.SePuede("brave", "C:\\x\\brave.exe") && Equipo.Parte(0, 0) == 0 && Equipo.Gigas(1.5 * (1 << 30)) == "1,5 GB" && Equipo.Gigas(300 * (1 << 20)) == "300 MB"
            && (Anillos.Punto(new Point(0, 0), 10, 0.25) - new Point(10, 0)).Length < 0.001
            && Barra.Tope(454, 1620, Rect.Empty) == 1620 && Barra.Tope(454, 1620, new Rect(1460, 0, 160, 60)) == 1460 && Barra.Tope(1200, 1620, new Rect(0, 0, 160, 60)) == 1620
            && Borde(150, 211, 5) == 6 && Borde(100, 211, 5) == 8 && Borde(170, 211, 5) == 4 && Borde(230, 211, 5) == 0
            && Idioma.EnIngles(null, "en") && !Idioma.EnIngles(null, "es") && !Idioma.EnIngles("es", "en") && Idioma.EnIngles("en", "es") && Idioma.EnIngles("", "de")
            && Iconos.Prueba() && EsVpn(NetworkInterfaceType.Ppp, "") && EsVpn(NetworkInterfaceType.Tunnel, "WireGuard Tunnel") && !EsVpn(NetworkInterfaceType.Ethernet, "Intel(R) Ethernet Connection (6) I219-LM")
            && Hueco(new DateTime(2026, 12, 1)) == 1 && Hueco(new DateTime(2026, 11, 1)) == 6;
        return bien && PruebaExtras() && Agenda.Prueba() ? 0 : 1;
    }

    static void Apuntar(Exception e)
    {
        var registro = new FileInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "errores.log"));
        // Un fallo repetido diez veces por segundo llenaría el disco
        try { if (!registro.Exists || registro.Length < 200000) File.AppendAllText(registro.FullName, DateTime.Now + " " + e + "\r\n\r\n"); }
        catch (Exception) { } // la carpeta puede ser de solo lectura: un fallo aquí sí cerraría la barra
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--prueba")) return Prueba();
        using (var turno = new Mutex(false, "NotchMusica"))
        using (var aviso = new EventWaitHandle(false, EventResetMode.AutoReset, "NotchAjustes"))
        {
            // Se espera un poco por si la anterior se está cerrando para reiniciarse. Si ya está puesta, que enseñe sus ajustes
            try { if (!turno.WaitOne(args.Length == 0 ? 500 : 3000)) { Win32.AllowSetForegroundWindow(-1); aviso.Set(); return 0; } } catch (AbandonedMutexException) { }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            // Un fallo suelto no debe dejar sin barra: se apunta y se sigue
            app.DispatcherUnhandledException += (o, e) =>
            {
                e.Handled = true;
                Apuntar(e.Exception);
            };
            var notch = new Notch(args.Length == 2 && args[0] == "--ver" ? args[1] : null);
            int estudio = Array.IndexOf(args, "--estudio");
            if (estudio >= 0) { notch.finEstudio = new DateTime(long.Parse(args[estudio + 1])); notch.descansando = bool.Parse(args[estudio + 2]); }
            Action abrir = () => app.Dispatcher.BeginInvoke(new Action(notch.AbrirAjustes));
            ThreadPool.RegisterWaitForSingleObject(aviso, (o, t) => abrir(), null, -1, false);
            if (args.Contains("--ajustes") || Registry.GetValue(ClaveNotch, "AjustesVistos", null) == null) abrir();
            return app.Run();
        }
    }
}

// Dónde está cada cosa en la barra de tareas, en píxeles
class Barra
{
    public class Boton { public string Id, Nombre; public Rect Caja; }

    public int Arriba, Abajo, Iconos, Bandeja, Sistema, Fin;
    public bool SeOculta;
    public List<Boton> Botones;

    // Devuelve null si no reconoce la barra: entonces no se tapa nada y queda la de Windows
    public static Barra Leer()
    {
        try
        {
            // Con Inicio abierto la barra parece vacía, pero la ventana interior donde se dibuja se puede leer siempre
            var ventana = Win32.FindWindow("Shell_TrayWnd", null);
            var raiz = AutomationElement.FromHandle(Win32.Hija(ventana, "Windows.UI.Input.InputSite.WindowClass"));
            var marco = AutomationElement.FromHandle(ventana).Current.BoundingRectangle;
            // Se pide todo de una vez: preguntar elemento por elemento sale mucho más caro
            var pedido = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
            foreach (var p in new[] { AutomationElement.ClassNameProperty, AutomationElement.NameProperty, AutomationElement.AutomationIdProperty, AutomationElement.BoundingRectangleProperty }) pedido.Add(p);
            AutomationElementCollection hallado;
            using (pedido.Activate()) hallado = raiz.FindAll(TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition);
            var todo = hallado.Cast<AutomationElement>().Where(e => !e.Cached.BoundingRectangle.IsEmpty)
                .Select(e => new { Clase = e.Cached.ClassName, Boton = new Boton { Id = e.Cached.AutomationId, Nombre = e.Cached.Name, Caja = e.Cached.BoundingRectangle } })
                .OrderBy(e => e.Boton.Caja.Left).ToList();

            var bandeja = todo.Where(e => e.Clase.StartsWith("SystemTray.")).ToList();
            // El de los widgets no es un icono más: con los iconos a la izquierda va pegado a la bandeja
            var widgets = todo.FirstOrDefault(e => e.Boton.Id == "WidgetsButton");
            var botones = todo.Where(e => e != widgets).Where(e => e.Clase == "ToggleButton" || e.Clase.StartsWith("Taskbar.TaskListButton")).Select(e => e.Boton).ToList();
            // La red va justo a la izquierda del volumen, y el reloj es lo último
            int volumen = bandeja.FindIndex(e => e.Clase == "SystemTray.OmniButtonCenter");
            var reloj = bandeja.LastOrDefault(e => e.Clase == "SystemTray.OmniButton");
            // Sin batería (sobremesa) Windows pone la red suelta y el reloj entre el volumen y los avisos, con otras clases:
            // el reloj es el botón redondeado más ancho (lleva la fecha) y el volumen, el de su izquierda
            if (reloj == null) reloj = bandeja.Where(e => e.Clase.StartsWith("SystemTray.OmniButton")).OrderByDescending(e => e.Boton.Caja.Width).FirstOrDefault();
            if (reloj == null) return null;
            if (volumen < 0) volumen = bandeja.IndexOf(reloj) - 1;
            var escritorio = bandeja.LastOrDefault(e => e.Clase == "SystemTray.ShowDesktopButton");
            if (volumen < 1) return null;
            return new Barra
            {
                Arriba = (int)marco.Top, Abajo = (int)marco.Bottom,
                Iconos = (int)botones.Max(e => e.Caja.Right),
                Bandeja = Tope(botones.Max(e => e.Caja.Right), bandeja[0].Boton.Caja.Left, widgets == null ? Rect.Empty : widgets.Boton.Caja),
                Sistema = (int)bandeja[volumen - 1].Boton.Caja.Left,
                Fin = (int)(escritorio ?? reloj).Boton.Caja.Right,
                SeOculta = Win32.SeOcultaSola(),
                Botones = botones
            };
        }
        catch (Exception) { return null; } // el Explorador se está reiniciando
    }

    // Hasta dónde llega el hueco libre: la bandeja, o el botón de widgets si está en medio
    public static int Tope(double iconos, double bandeja, Rect widgets)
    {
        return (int)(!widgets.IsEmpty && widgets.Left >= iconos ? Math.Min(bandeja, widgets.Left) : bandeja);
    }
}

// La batería: una pila tumbada que se llena, con el número dentro. Parada es un dibujo fijo; el brillo que la recorre solo sale cargando
class Pila : StackPanel
{
    public static readonly Color Rojo = Color.FromRgb(0xFF, 0x45, 0x3A);
    static readonly Color Verde = Color.FromRgb(0x30, 0xD1, 0x58), Blanco = Color.FromRgb(0xF2, 0xF2, 0xF2), Amarillo = Color.FromRgb(0xFF, 0xD6, 0x0A);
    public static readonly Brush Cargando = new SolidColorBrush(Verde);
    readonly double ancho;
    readonly Border relleno;
    readonly RectangleGeometry corte, forma;
    readonly System.Windows.Shapes.Rectangle brillo;
    readonly TranslateTransform paso = new TranslateTransform(-1000, 0); // fuera, hasta que le toque pasar
    readonly TextBlock[] numeros = new TextBlock[2];
    readonly System.Windows.Shapes.Path[] rayos = new System.Windows.Shapes.Path[2];
    readonly bool conNumero;
    readonly Grid cuerpo;
    bool claro; // va sobre una barra clara. La grande, en su panel oscuro, nunca
    int nivel = -1;
    bool? cargando;
    bool ahorrando, moviendo;

    public Pila(double ancho, double alto, bool conNumero)
    {
        this.ancho = ancho;
        this.conNumero = conNumero;
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        double radio = alto * 0.32;
        corte = new RectangleGeometry(new Rect(0, 0, 0, alto));
        forma = new RectangleGeometry(new Rect(0, 0, ancho, alto), radio, radio);

        brillo = new System.Windows.Shapes.Rectangle
        {
            Width = ancho * 0.5, Height = alto, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = paso, Visibility = Visibility.Collapsed,
            Fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0x70, 255, 255, 255), 0.5), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }, 0)
        };
        relleno = new Border();
        // El texto va dos veces, claro sobre lo vacío y oscuro sobre lo lleno, para que se lea a cualquier nivel
        var llena = new Grid { Clip = corte };
        llena.Children.Add(relleno);
        llena.Children.Add(brillo);
        llena.Children.Add(Texto(1, alto));
        cuerpo = new Grid { Width = ancho, Height = alto, Clip = forma, Background = new SolidColorBrush(Color.FromArgb(0x48, 255, 255, 255)) };
        cuerpo.Children.Add(Texto(0, alto));
        cuerpo.Children.Add(llena);
        if (Aero.Puesto) cuerpo.Children.Add(new Border
        {
            Height = alto * 0.48, VerticalAlignment = VerticalAlignment.Top,
            Background = new LinearGradientBrush(Color.FromArgb(0x58, 255, 255, 255), Color.FromArgb(0x18, 255, 255, 255), 90)
        });
        Children.Add(cuerpo);
        Children.Add(new Border
        {
            Width = Math.Max(2, alto * 0.11), Height = alto * 0.36, Margin = new Thickness(1, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(0, alto * 0.1, alto * 0.1, 0), Background = new SolidColorBrush(Color.FromArgb(0x70, 255, 255, 255))
        });
    }

    StackPanel Texto(int capa, double alto)
    {
        numeros[capa] = new TextBlock { FontSize = alto * 0.75, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -1, 0, 0) };
        double tam = alto * (conNumero ? 0.56 : 0.62);
        rayos[capa] = new System.Windows.Shapes.Path { Data = Geometry.Parse("M6,0 L0,9 L4,9 L3,16 L10,6 L5.6,6 Z"), Stretch = Stretch.Uniform, Height = tam, Margin = new Thickness(conNumero ? 1.5 : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var t = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        if (conNumero) t.Children.Add(numeros[capa]);
        t.Children.Add(rayos[capa]);
        return t;
    }

    public void Aclarar()
    {
        claro = Tono.Claro;
        cuerpo.Background = new SolidColorBrush(Tono.Velo(0x48));
        ((Border)Children[1]).Background = new SolidColorBrush(Tono.Velo(0x70));
        cargando = null; // que se repinte entera
    }

    // La vacía para que se llene otra vez
    public void Llenar()
    {
        nivel = -1;
        corte.BeginAnimation(RectangleGeometry.RectProperty, null);
        corte.Rect = new Rect(0, 0, 0, forma.Rect.Height);
    }

    // Una pasada suelta que acaba: una animación viva obliga a Windows a repintar aunque no se mueva nada
    public void Brillar()
    {
        if (!moviendo) return;
        var d = new DoubleAnimation(-ancho * 0.5, ancho * 1.6, TimeSpan.FromSeconds(1.5)) { FillBehavior = FillBehavior.Stop };
        Timeline.SetDesiredFrameRate(d, 20);
        paso.BeginAnimation(TranslateTransform.XProperty, d);
    }

    public void Pintar(int porcentaje, bool corriente, bool ahorro, bool mover)
    {
        if (corriente && cargando == false) Llenar();
        if (nivel == porcentaje && cargando == corriente && ahorrando == ahorro && moviendo == mover) return;

        var color = ahorro ? Amarillo : corriente ? Verde : porcentaje <= 20 ? Rojo : claro ? Tono.Tinta.Color : Blanco;
        relleno.Background = new SolidColorBrush(color);
        for (int i = 0; i < 2; i++)
        {
            numeros[i].Text = porcentaje.ToString();
            numeros[i].Foreground = rayos[i].Fill = i == 0 ? (claro ? Tono.Tinta : Brushes.White) : color == Rojo || color == Tono.Tinta.Color ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x10, 0x14, 0x18));
            rayos[i].Visibility = corriente ? Visibility.Visible : Visibility.Collapsed;
        }
        if (nivel != porcentaje)
        {
            // Nunca menos del 6 %, para que se vea que queda algo
            var lleno = new Rect(0, 0, ancho * Math.Max(6, porcentaje) / 100, forma.Rect.Height);
            corte.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(lleno, TimeSpan.FromMilliseconds(900)) { EasingFunction = new CubicEase() });
        }
        brillo.Visibility = mover ? Visibility.Visible : Visibility.Collapsed;
        nivel = porcentaje; cargando = corriente; ahorrando = ahorro; moviendo = mover;
    }
}

static class Pantalla
{
    static ManagementEventWatcher vigia;

    public static void Escuchar(Action<int> alCambiar)
    {
        try
        {
            vigia = new ManagementEventWatcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessEvent");
            vigia.EventArrived += (o, e) => alCambiar((byte)e.NewEvent["Brightness"]);
            vigia.Start();
        }
        catch (ManagementException) { } // monitor externo: no avisa
    }

    // -1 si no se puede cambiar
    public static int Brillo()
    {
        try
        {
            using (var b = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                foreach (ManagementObject m in b.Get()) return (byte)m["CurrentBrightness"];
        }
        catch (ManagementException) { }
        int externo = -1;
        Monitor((m, min, ahora, max) => externo = (int)Math.Round((ahora - min) * 100.0 / (max - min)));
        return externo;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Fisico { public IntPtr Mango; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Nombre; }

    static readonly object turno = new object();

    // Los monitores externos se manejan por el cable (DDC/CI), si lo tienen activado. Cada pregunta tarda unos 50 ms
    static void Monitor(Action<IntPtr, int, int, int> usar)
    {
        lock (turno)
        {
            var principal = MonitorFromPoint(0, 1);
            int cuantos, min, ahora, max;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(principal, out cuantos) || cuantos == 0) return;
            var fisicos = new Fisico[cuantos];
            if (!GetPhysicalMonitorsFromHMONITOR(principal, cuantos, fisicos)) return;
            try { if (GetMonitorBrightness(fisicos[0].Mango, out min, out ahora, out max) && max > min) usar(fisicos[0].Mango, min, ahora, max); }
            finally { DestroyPhysicalMonitors(cuantos, fisicos); }
        }
    }

    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(long punto, int cual);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out int cuantos);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, int cuantos, [Out] Fisico[] fisicos);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr mango, out int min, out int ahora, out int max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr mango, int brillo);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(int cuantos, Fisico[] fisicos);

    public static void Poner(int brillo)
    {
        bool hecho = false;
        try
        {
            using (var b = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                foreach (ManagementObject m in b.Get()) { m.InvokeMethod("WmiSetBrightness", new object[] { 0u, (byte)brillo }); hecho = true; }
        }
        catch (ManagementException) { }
        if (!hecho) Monitor((m, min, ahora, max) => SetMonitorBrightness(m, min + (int)Math.Round(brillo * (max - min) / 100.0)));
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
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);

    [StructLayout(LayoutKind.Sequential)] public struct Punto { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct DatosBarra { public int Tamano; public IntPtr Ventana; public int Mensaje, Borde; public Rect Caja; public IntPtr Extra; }
    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(int que, ref DatosBarra d);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Punto p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int tecla);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string clase, string titulo);
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int cual);
    [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, int f, IntPtr e);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleBitmap(IntPtr h, int an, int al);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr h, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr a, int x, int y, int an, int al, IntPtr de, int x2, int y2, int modo);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr h);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowBand(IntPtr h, out int capa);
    public delegate void PorEvento(IntPtr a, int b, IntPtr c, int d, int e, int f, int g);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(int desde, int hasta, IntPtr m, PorEvento f, int pid, int hilo, int opciones);
    public delegate bool PorVentana(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, PorVentana f, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr tras, int x, int y, int an, int al, int opciones);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern int GetPixel(IntPtr dc, int x, int y);

    // A veces la barra se queda atascada en la capa alta y ahí no hay forma de engancharse: abrir y cerrar Inicio la baja
    public static async void BajarBarra()
    {
        int capa;
        if (!GetWindowBand(FindWindow("Shell_TrayWnd", null), out capa) || capa == 1 || PantallaCompleta()) return; // no sacar a nadie de un juego
        Tecla(0x5B);
        await Task.Delay(500);
        var s = new StringBuilder(64);
        GetClassName(GetForegroundWindow(), s, 64);
        if (s.ToString() == "Windows.UI.Core.CoreWindow") Tecla(0x1B); // solo si lo que hay delante es Inicio
    }

    static void Tecla(byte k) { keybd_event(k, 0, 0, IntPtr.Zero); keybd_event(k, 0, 2, IntPtr.Zero); }

    // Con Inicio abierto, Windows sube la barra a una capa a la que no llega ninguna ventana normal.
    // Si la barra es nuestra dueña, subimos y bajamos con ella y siempre quedamos delante
    public static void Enganchar(IntPtr h)
    {
        var barra = FindWindow("Shell_TrayWnd", null);
        if (barra == IntPtr.Zero) return;
        const int quieta = 0x213; // sin mover, sin cambiar de tamaño, sin quitar el foco y sin arrastrar a la barra de Windows, que taparía una presentación
        int capa;
        if (GetWindowBand(barra, out capa) && capa != 1)
        {
            // En la capa alta Windows no deja ver ni el orden ni la dueña: se sube siempre. Y engancharse ahí no sirve
            SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, quieta);
            return;
        }
        if (GetWindow(h, 4) != barra) // 4: la dueña
        {
            SetWindowLongPtr(h, -8, barra);
            SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, quieta);
            return;
        }
        // Al mostrar el escritorio la barra se adelanta igualmente. 3: la ventana que está justo encima
        for (var w = GetWindow(h, 3); w != IntPtr.Zero; w = GetWindow(w, 3))
            if (w == barra) { SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, quieta); return; }
    }

    // El cartel de volumen y brillo de Windows saldría repetido con el nuestro. Minimizado, Windows lo sigue usando pero no se ve
    public static void CartelDeWindows(bool mostrar)
    {
        int capa;
        for (var h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, "XamlExplorerHostIslandWindow", null)) != IntPtr.Zero;)
        {
            if (!GetWindowBand(h, out capa) || capa != 18 || IsIconic(h) != mostrar) continue; // en otras capas está la multitarea
            ShowWindowAsync(h, mostrar ? 4 : 7); // sin quitarle el foco a nadie
            if (mostrar) ShowWindowAsync(h, 0); // que no se quede puesto
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr madre, IntPtr tras, string clase, string titulo);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int como);

    public static IntPtr Hija(IntPtr madre, string clase)
    {
        var hallada = IntPtr.Zero;
        EnumChildWindows(madre, (h, l) =>
        {
            var s = new StringBuilder(64);
            GetClassName(h, s, 64);
            if (s.ToString() != clase) return true;
            hallada = h;
            return false;
        }, IntPtr.Zero);
        return hallada;
    }

    public static bool SeOcultaSola()
    {
        var d = new DatosBarra { Tamano = Marshal.SizeOf(typeof(DatosBarra)) };
        return (SHAppBarMessage(4, ref d).ToInt64() & 1) != 0;
    }

    public static Color? Pixel(Punto p)
    {
        var pantalla = GetDC(IntPtr.Zero);
        uint c = (uint)GetPixel(pantalla, p.X, p.Y);
        ReleaseDC(IntPtr.Zero, pantalla);
        return c == 0xFFFFFFFF ? (Color?)null : Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16));
    }

    // null si Windows no deja mirar, como con la sesión bloqueada. De una sola copia: preguntar a la pantalla píxel a píxel espera un fotograma por cada uno
    public static List<Color> Colores(int y, IEnumerable<int> xs)
    {
        int ancho = GetSystemMetrics(0);
        IntPtr pantalla = GetDC(IntPtr.Zero), copia = CreateCompatibleDC(pantalla), mapa = CreateCompatibleBitmap(pantalla, ancho, 1);
        IntPtr previo = SelectObject(copia, mapa);
        bool bien = BitBlt(copia, 0, 0, ancho, 1, pantalla, 0, y, 0xCC0020);
        var lista = !bien ? null : xs.Select(x => GetPixel(copia, x, 0)).Select(c => Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16))).ToList();
        SelectObject(copia, previo);
        DeleteObject(mapa);
        DeleteDC(copia);
        ReleaseDC(IntPtr.Zero, pantalla);
        return lista;
    }

    // ponytail: solo mira la pantalla principal, que es donde está la barra con el reloj
    public static bool PantallaCompleta()
    {
        var h = GetForegroundWindow();
        if (h != IntPtr.Zero && CubrePrincipal(h)) return true;
        if (GetSystemMetrics(80) < 2) return false;
        // Con dos pantallas, el vídeo puede seguir en la principal mientras se usa la otra: manda la primera ventana que haya en ella
        bool cubre = false;
        EnumWindows((w, l) =>
        {
            Rect r;
            if (!IsWindowVisible(w) || IsIconic(w) || (GetWindowLong(w, -20) & 0x080000A0) != 0) return true; // ni herramientas ni capas que dejan pasar el ratón
            if (Tapada(w)) return true;
            if (!GetWindowRect(w, out r) || Math.Min(r.R, GetSystemMetrics(0)) - Math.Max(r.L, 0) < 200 || Math.Min(r.B, GetSystemMetrics(1)) - Math.Max(r.T, 0) < 200) return true;
            cubre = CubrePrincipal(w);
            return false;
        }, IntPtr.Zero);
        return cubre;
    }

    // Windows la da por visible, pero está en otro escritorio virtual o es una aplicación dormida
    public static bool Tapada(IntPtr h)
    {
        int si;
        return DwmGetWindowAttribute(h, 14, out si, 4) == 0 && si != 0;
    }

    static bool CubrePrincipal(IntPtr h)
    {
        Rect r;
        if (!GetWindowRect(h, out r) || r.L > 0 || r.T > 0 || r.R < GetSystemMetrics(0) || r.B < GetSystemMetrics(1)) return false;
        var clase = new StringBuilder(64);
        GetClassName(h, clase, 64);
        // El escritorio, Alt+Tab y el menú Inicio también ocupan toda la pantalla
        return !new[] { "Progman", "WorkerW", "XamlExplorerHostIslandWindow", "Windows.UI.Core.CoreWindow" }.Contains(clase.ToString());
    }

    public static int AltoReal()
    {
        var m = new Modo { Tamano = (short)Marshal.SizeOf(typeof(Modo)) };
        return EnumDisplaySettings(null, -1, ref m) ? m.Alto : GetSystemMetrics(1);
    }

    // DEVMODE: solo interesa el alto
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Modo
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] string nombre;
        short a, b; public short Tamano; short c; int d, e1, e2, e3, e4; short f, g, h, i, j;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] string formulario;
        short k; int bits, ancho; public int Alto; int l, m, n, o, p, q, r, s, t, u;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string pantalla, int cual, ref Modo m);
    [DllImport("user32.dll")] public static extern bool EnumWindows(PorVentana f, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int cual, out int valor, int tamano);
}

static class Energia
{
    // Los mismos tres de Configuración. Windows no publica estas dos funciones de modo: si fallan, la fila no sale
    public static readonly Dictionary<string, Guid> Modos = new Dictionary<string, Guid>
    {
        { "Eficiencia", new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a") },
        { "Equilibrado", Guid.Empty },
        { "Rendimiento", new Guid("ded574b5-45a0-4f42-8737-46345c09c238") }
    };
    static Guid grupo = new Guid("de830923-a562-41af-a086-e3a2c6bad2da"), umbral = new Guid("e69653ca-cf7f-4f05-aa73-cb833fa90ad4");
    const string Clave = @"HKEY_CURRENT_USER\Software\Notch";

    public static Guid? Modo()
    {
        Guid g;
        try { return PowerGetEffectiveOverlayScheme(out g) == 0 ? g : (Guid?)null; }
        catch (EntryPointNotFoundException) { return null; }
    }

    public static void PonerModo(Guid modo) { PowerSetActiveOverlayScheme(modo); }

    // El ahorro salta cuando la batería baja de un tanto por ciento. Con 100 salta siempre que no esté enchufado
    public static bool AhorraSiempre() { return Umbral() == 100; }

    public static void AhorrarSiempre(bool si)
    {
        uint antes = Umbral();
        if (si && antes < 100) Microsoft.Win32.Registry.SetValue(Clave, "Ahorro", (int)antes);
        uint nuevo = si ? 100 : (uint)(int)(Microsoft.Win32.Registry.GetValue(Clave, "Ahorro", 30) ?? 30);
        ConPlan(p => { PowerWriteDCValueIndex(IntPtr.Zero, p, ref grupo, ref umbral, nuevo); PowerSetActiveScheme(IntPtr.Zero, p); });
    }

    static uint Umbral()
    {
        uint n = 0;
        ConPlan(p => PowerReadDCValueIndex(IntPtr.Zero, p, ref grupo, ref umbral, out n));
        return n;
    }

    static void ConPlan(Action<IntPtr> accion)
    {
        IntPtr plan;
        if (PowerGetActiveScheme(IntPtr.Zero, out plan) != 0) return;
        try { accion(plan); } finally { Marshal.FreeHGlobal(plan); }
    }

    [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid modo);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(Guid modo);
    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr raiz, out IntPtr plan);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr raiz, IntPtr plan);
    [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr raiz, IntPtr plan, ref Guid grupo, ref Guid cual, out uint n);
    [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr raiz, IntPtr plan, ref Guid grupo, ref Guid cual, uint n);
}

static class Audio
{
    // Se pide el dispositivo cada vez para seguir al que esté activo (cascos, altavoces)
    public static void Usar(Action<IAudioEndpointVolume> accion, int flujo = 0) { Abrir(accion, flujo); }

    // Windows no da una forma oficial de cambiar la salida; esta interfaz es la que usan todos los programas que lo hacen
    public static void Elegir(string id)
    {
        try
        {
            var p = (IPolicyConfig)new PolicyConfig();
            for (int papel = 0; papel < 3; papel++) p.SetDefaultEndpoint(id, papel);
        }
        catch (COMException) { } // se acaba de desconectar
    }

    static IAudioEndpointVolume escuchado;
    static OyenteVolumen oyente;

    // Avisa, desde otro hilo, cada vez que cambia el volumen de la salida activa. Hay que repetirlo al cambiar de salida
    public static void Escuchar(Action alCambiar)
    {
        if (escuchado != null)
        {
            try { escuchado.UnregisterControlChangeNotify(oyente); } catch (COMException) { } // ya no está conectada
            Marshal.ReleaseComObject(escuchado);
            escuchado = null;
        }
        Soltar(); // el medidor también es de la salida de antes
        oyente = new OyenteVolumen { AlCambiar = alCambiar };
        Usar(v =>
        {
            v.RegisterControlChangeNotify(oyente);
            escuchado = Conservar(v);
        });
    }

    // Abrir suelta lo suyo al acabar: se coge otra referencia para que siga vivo
    static T Conservar<T>(T v)
    {
        var p = Marshal.GetIUnknownForObject(v);
        try { return (T)Marshal.GetObjectForIUnknown(p); }
        finally { Marshal.Release(p); }
    }

    static IAudioMeterInformation medidor;

    // Lo fuerte que suena ahora mismo, de 0 a 1. Se pregunta diez veces por segundo y abrirlo cuesta casi 2 ms: se queda abierto hasta que cambia la salida
    public static double Nivel()
    {
        float n = 0;
        if (medidor == null) Abrir<IAudioMeterInformation>(m => medidor = Conservar(m));
        if (medidor == null) return 0;
        try { medidor.GetPeakValue(out n); }
        catch (COMException) { Soltar(); } // se ha desconectado
        return n;
    }

    static void Soltar()
    {
        if (medidor != null) Marshal.ReleaseComObject(medidor);
        medidor = null;
    }

    // flujo: 0 es lo que suena, 1 el micrófono
    public static void Abrir<T>(Action<T> accion, int flujo = 0)
    {
        object lista = null, v = null;
        IMMDevice d = null;
        try
        {
            var id = typeof(T).GUID;
            lista = new MMDeviceEnumerator();
            ((IMMDeviceEnumerator)lista).GetDefaultAudioEndpoint(flujo, 1, out d);
            d.Activate(ref id, 23, IntPtr.Zero, out v);
            accion((T)v);
        }
        catch (COMException) { } // no hay ninguna salida de audio conectada
        finally
        {
            // Esto se llama diez veces por segundo: no se espera a que los recoja .NET
            foreach (var o in new[] { v, d, lista }) if (o != null) Marshal.ReleaseComObject(o);
        }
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

[ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfig { }

[ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPolicyConfig
{
    // Los diez primeros no se usan, pero tienen que estar para que el último caiga en su sitio
    void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J();
    void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int papel);
}

[ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioMeterInformation
{
    void GetPeakValue(out float n);
}

[ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolumeCallback
{
    [PreserveSig] int OnNotify(IntPtr datos);
}

[ComVisible(true)]
public class OyenteVolumen : IAudioEndpointVolumeCallback
{
    internal Action AlCambiar;
    int IAudioEndpointVolumeCallback.OnNotify(IntPtr datos) { AlCambiar(); return 0; }
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    void RegisterControlChangeNotify(IAudioEndpointVolumeCallback n);
    void UnregisterControlChangeNotify(IAudioEndpointVolumeCallback n);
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
