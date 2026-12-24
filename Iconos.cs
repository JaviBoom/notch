using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// Pinta nuestros iconos justo encima de los de Windows y deja pasar los clics.
// Abrir, anclar, arrastrar, las miniaturas y los menús los sigue llevando la barra de verdad, que está debajo.
class Iconos
{
    class Celda
    {
        public string Id;
        public Rect Caja; // en píxeles
        public Border Marca;
        public bool Encima;
    }

    readonly Window win;
    readonly IntPtr ventana;
    readonly Canvas lienzo = new Canvas();
    readonly DispatcherTimer reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
    readonly Dictionary<string, ImageSource> iconos = new Dictionary<string, ImageSource>();
    readonly HashSet<string> atencion = new HashSet<string>();
    readonly List<Celda> celdas = new List<Celda>();
    readonly int mensajeShell;
    string pintado = "", activa = "";
    bool mostrar, arrastrando;
    Win32.Punto pulsadoEn;
    bool pulsado;
    Barra ultimaBarra;
    double ultimaF;
    int vuelta; // solo se pinta la última que se ha pedido
    HashSet<string> ultimosAvisos;

    // Con el botón central, Windows abre otra ventana del programa. Si se activa, cierra la que se usó la última
    public bool CierraCentral;
    public event Action Escritorio = delegate { };
    IntPtr gancho, porCerrar;
    readonly PorRaton alRaton; // hay que guardarla: Windows la llama y .NET no lo sabe
    DatosRaton clicAntes;

    // Se ha abierto, cerrado o activado una ventana: hay que volver a leer la barra
    public event Action Cambio = delegate { };

    public Iconos()
    {
        win = new Window
        {
            Title = "Notch iconos", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = null,
            Topmost = true, ShowInTaskbar = false, ShowActivated = false, Content = lienzo, SnapsToDevicePixels = true, UseLayoutRounding = true
        };
        ventana = new WindowInteropHelper(win).EnsureHandle();
        // 0x20: los clics la atraviesan
        Win32.SetWindowLong(ventana, -20, Win32.GetWindowLong(ventana, -20) | 0x08000000 | 0x80 | 0x20);

        mensajeShell = RegisterWindowMessage("SHELLHOOK");
        HwndSource.FromHwnd(ventana).AddHook(Mensaje);
        RegisterShellHookWindow(ventana);
        activa = Aplicacion.DeVentana(Win32.GetForegroundWindow());
        alRaton = AlRaton;
        reloj.Tick += (o, e) => MirarRaton();
        reloj.Start();
    }

    IntPtr Mensaje(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool hecho)
    {
        if (msg != mensajeShell) return IntPtr.Zero;
        int que = w.ToInt32();
        if (que == 4 || que == 0x8004) // ventana activada
        {
            Win32.Enganchar(ventana);
            activa = Aplicacion.DeVentana(l);
            atencion.Remove(activa);
            if (ultimaBarra != null) Pintar(ultimaBarra, ultimaF, ultimosAvisos); // marcar la activa sin esperar a leer la barra
            Cambio();
        }
        else if (que == 0x8006) // pide atención
        {
            string id = Aplicacion.DeVentana(l);
            if (id != "" && id != activa && atencion.Add(id)) Cambio();
        }
        else if (que == 1 || que == 2) Cambio(); // creada o cerrada
        return IntPtr.Zero;
    }

    public void Mostrar(bool si)
    {
        mostrar = si && celdas.Count > 0;
        bool ver = mostrar && !arrastrando;
        if (ver && !win.IsVisible) win.Show();
        else if (!ver && win.IsVisible) win.Hide();
        Win32.Enganchar(ventana);
    }

    public void Subir() { if (win.IsVisible) Win32.Enganchar(ventana); }

    // f pasa de píxeles a unidades de WPF
    public async void Pintar(Barra b, double f, HashSet<string> conAvisos)
    {
        if (arrastrando) return;
        ultimaBarra = b; ultimaF = f; ultimosAvisos = conAvisos;
        // Por arriba se dejan ver 3 píxeles de la barra de verdad, y de ahí se copia el color de cada trozo
        // En otro hilo: copiar de la pantalla espera un fotograma, y aquí se nota al cambiar de ventana
        int esta = ++vuelta;
        var colores = await System.Threading.Tasks.Task.Run(() => Win32.Colores(b.Arriba + 2, b.Botones.Select(x => (int)x.Caja.Left + 1).Concat(new[] { b.Iconos - 1 })));
        if (colores == null || esta != vuelta || arrastrando) return;
        string clave = f + "|" + Tono.Claro + "|" + string.Join("", colores) + "|" + activa + "|" + b.Arriba + "|" + string.Join("|", b.Botones.Select(x => x.Id + x.Nombre + x.Caja + (conAvisos.Contains(x.Id) || atencion.Contains(x.Id))));
        if (clave == pintado) return;
        pintado = clave;

        win.Left = 0;
        win.Top = b.Arriba * f;
        win.Width = Math.Max(1, b.Iconos * f);
        win.Height = (b.Abajo - b.Arriba) * f;
        lienzo.Children.Clear();
        celdas.Clear();
        Win32.Punto raton;
        bool hayRaton = Win32.GetCursorPos(out raton);
        double antes = b.Botones[0].Caja.Left * f; // con los iconos centrados, a la izquierda puede estar el tiempo de Windows
        for (int i = 0; i < b.Botones.Count; i++)
        {
            var x = b.Botones[i];
            var relleno = new LinearGradientBrush(colores[i], colores[i + 1], 0);
            double izq = x.Caja.Left * f, ancho = x.Caja.Width * f;
            var dibujo = Dibujo(x.Id, x.Nombre, f);
            // La búsqueda puesta como cuadro (no solo la lupa): una lupa suelta en medio dejaba un hueco a cada lado
            if (x.Id == "SearchButton" && x.Caja.Width > x.Caja.Height * 2) dibujo = null;
            if (dibujo == null) { antes = izq + ancho; continue; } // sin icono: se deja ver el de Windows

            // Cada celda tapa también el hueco que la separa de la anterior
            var tapa = new Border { Background = relleno, Width = izq + ancho - antes, Height = win.Height - 3 * f };
            Canvas.SetTop(tapa, 3 * f);
            Canvas.SetLeft(tapa, antes);
            lienzo.Children.Add(tapa);
            antes = izq + ancho;

            bool esActiva = x.Id == activa && activa != "";
            bool encima = hayRaton && x.Caja.Contains(new Point(raton.X, raton.Y));
            var marca = new Border { CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(Velo(esActiva, encima)), Margin = new Thickness(2, 4, 2, 4) };
            var celda = new Grid { Width = ancho, Height = win.Height };
            celda.Children.Add(marca);
            if (Aero.Puesto && esActiva) { marca.BorderThickness = new Thickness(1); marca.BorderBrush = Aero.Pincel("PanelBorde", Colors.White); marca.Child = new Border { CornerRadius = new CornerRadius(6), Background = Aero.Pincel("Activa", Colors.White) }; }
            dibujo.HorizontalAlignment = HorizontalAlignment.Center;
            dibujo.VerticalAlignment = VerticalAlignment.Center;
            celda.Children.Add(dibujo);
            celda.Children.Add(Puntos(Ventanas(x.Nombre), esActiva));
            if (conAvisos.Contains(x.Id) || (atencion.Contains(x.Id) && Ventanas(x.Nombre) > 0))
                celda.Children.Add(new Ellipse
                {
                    Width = 9, Height = 9, Fill = new SolidColorBrush(Pila.Rojo), Stroke = new SolidColorBrush(colores[i]), StrokeThickness = 1.5,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(23, 0, 0, 21)
                });
            Canvas.SetLeft(celda, izq);
            lienzo.Children.Add(celda);
            celdas.Add(new Celda { Id = x.Id, Caja = x.Caja, Marca = marca, Encima = encima });
        }
        MirarRaton();
    }

    static Color Velo(bool activa, bool encima)
    {
        return Tono.Velo((byte)((activa ? 0x1C : 0) + (encima ? 0x20 : 0)));
    }

    static StackPanel Puntos(int ventanas, bool activa)
    {
        var fila = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 5) };
        for (int i = 0; i < Math.Min(3, ventanas); i++)
            fila.Children.Add(new Ellipse { Width = 4, Height = 4, Margin = new Thickness(1.5, 0, 1.5, 0), Fill = Tono.Tinta, Opacity = activa ? 1 : 0.55 });
        return fila;
    }

    FrameworkElement Dibujo(string id, string nombre, double f)
    {
        var deAero = Aero.Dibujo(id);
        if (deAero != null) return new Image { Source = deAero, Width = 28, Height = 28 };
        if (id == "StartButton")
        {
            var logo = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Width = 20, Height = 20 };
            for (int k = 0; k < 4; k++) logo.Children.Add(new Rectangle { Fill = Tono.Tinta, RadiusX = 2, RadiusY = 2, Margin = new Thickness(1) });
            return logo;
        }
        if (id == "SearchButton") return Trazo("M8.5,2.5 A6,6 0 1 1 8.49,2.5 Z M13,13 L17.8,17.8");
        if (id == "TaskViewButton") return Trazo("M4.5,6.5 H11 A2,2 0 0 1 13,8.5 V15 A2,2 0 0 1 11,17 H4.5 A2,2 0 0 1 2.5,15 V8.5 A2,2 0 0 1 4.5,6.5 Z M7,2.8 H14.7 A2,2 0 0 1 16.7,4.8 V12.5");
        if (!id.StartsWith("Appid: ")) return null;

        ImageSource img;
        int lado = (int)Math.Round(26 / f);
        if (!iconos.TryGetValue(id + lado, out img)) img = Aplicacion.Icono(id.Substring(7), nombre, lado);
        if (img == null) return null; // no se guarda: recién encendido el PC puede fallar y luego ir bien
        iconos[id + lado] = img;
        // A su tamaño exacto en píxeles, para que salga nítido
        return new Image { Source = img, Width = img.Width * f, Height = img.Height * f };
    }

    // Dibujos propios sobre una cuadrícula de 20, con el mismo peso que el logo de Inicio
    public static Path Trazo(string datos)
    {
        return new Path
        {
            Data = Geometry.Parse(datos), Width = 20, Height = 20, Stroke = Tono.Tinta, StrokeThickness = 2.2,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
        };
    }

    // "Brave: 2 ventanas en ejecución anclado" -> 2. Con ventanas acopladas pone "Terminal - 2 ventanas..." o "Terminal-1 ventana...".
    // En inglés, "Brave - 2 running windows pinned", sin probar en uno de verdad. ponytail: en otros idiomas no salen los puntos
    public static int Ventanas(string nombre)
    {
        var m = Regex.Match(nombre, @"(\d{1,3}) (ventana|running window)", RegexOptions.RightToLeft);
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }

    // El gancho ve pasar todo lo del ratón, así que solo se pone mientras está encima de la barra
    void PonerGancho(bool si)
    {
        if (si == (gancho != IntPtr.Zero) || porCerrar != IntPtr.Zero) return; // a medio clic no se quita: a Windows le llegaría solo la suelta
        if (si) gancho = SetWindowsHookEx(14, alRaton, GetModuleHandle(null), 0);
        else { UnhookWindowsHookEx(gancho); gancho = IntPtr.Zero; }
    }

    IntPtr AlRaton(int n, IntPtr que, IntPtr datos)
    {
        int msg = que.ToInt32();
        if (n < 0 || (msg != 0x201 && msg != 0x207 && msg != 0x208)) return CallNextHookEx(gancho, n, que, datos);
        var d = (DatosRaton)Marshal.PtrToStructure(datos, typeof(DatosRaton));
        var punto = new Point(d.Donde.X, d.Donde.Y);
        if (msg == 0x207 && CierraCentral)
        {
            var celda = celdas.FirstOrDefault(c => c.Caja.Contains(punto));
            porCerrar = celda == null ? IntPtr.Zero : Aplicacion.Delante(celda.Id);
            if (porCerrar != IntPtr.Zero) { clicAntes = d; return new IntPtr(1); } // que no le llegue a Windows
        }
        else if (msg == 0x208 && porCerrar != IntPtr.Zero)
        {
            // Como con cualquier botón: si se suelta en otro sitio, no se hace nada
            if (celdas.Any(c => c.Caja.Contains(punto) && c.Caja.Contains(new Point(clicAntes.Donde.X, clicAntes.Donde.Y)))) Aplicacion.Cerrar(porCerrar);
            porCerrar = IntPtr.Zero;
            return new IntPtr(1);
        }
        else if (msg == 0x201)
        {
            if (EnHueco(d.Donde) && EsDoble(clicAntes, d, GetDoubleClickTime())) { clicAntes = new DatosRaton(); win.Dispatcher.BeginInvoke(new Action(() => Escritorio())); }
            else clicAntes = EnHueco(d.Donde) ? d : new DatosRaton();
        }
        return CallNextHookEx(gancho, n, que, datos);
    }

    // Donde la barra de Windows está vacía y no hay nada nuestro
    bool EnHueco(Win32.Punto p)
    {
        if (p.X < ultimaBarra.Iconos || p.X >= ultimaBarra.Bandeja) return false;
        var clase = new StringBuilder(64);
        Win32.GetClassName(GetAncestor(WindowFromPoint(p), 2), clase, 64);
        return clase.ToString() == "Shell_TrayWnd";
    }

    static bool EsDoble(DatosRaton a, DatosRaton b, uint margen)
    {
        return a.Hora != 0 && b.Hora - a.Hora <= margen && Math.Abs(a.Donde.X - b.Donde.X) < 6 && Math.Abs(a.Donde.Y - b.Donde.Y) < 6;
    }

    public static bool Prueba()
    {
        Func<int, uint, DatosRaton> clic = (x, hora) => new DatosRaton { Donde = new Win32.Punto { X = x, Y = 5 }, Hora = hora };
        return EsDoble(clic(10, 1000), clic(12, 1300), 500) && !EsDoble(clic(10, 1000), clic(12, 1600), 500) && !EsDoble(clic(10, 1000), clic(40, 1300), 500) && !EsDoble(new DatosRaton(), clic(0, 100), 500);
    }

    void MirarRaton()
    {
        if (!mostrar) { PonerGancho(false); return; }
        Win32.Punto p;
        if (!Win32.GetCursorPos(out p)) return;
        var punto = new Point(p.X, p.Y);
        bool dentro = celdas.Any(c => c.Caja.Contains(punto));
        PonerGancho(p.Y >= ultimaBarra.Arriba && p.Y < ultimaBarra.Abajo && p.X < ultimaBarra.Bandeja);

        // Mientras se arrastra un icono se aparta el nuestro, para ver cómo se mueve el de verdad
        bool abajo = (Win32.GetAsyncKeyState(1) & 0x8000) != 0;
        if (abajo && !pulsado && dentro) pulsadoEn = p;
        else if (abajo && !pulsado) pulsadoEn = new Win32.Punto { X = -9999 };
        pulsado = abajo;
        if (abajo && !arrastrando && pulsadoEn.X != -9999 && Math.Abs(p.X - pulsadoEn.X) + Math.Abs(p.Y - pulsadoEn.Y) > 10) { arrastrando = true; win.Hide(); }
        else if (!abajo && arrastrando)
        {
            arrastrando = false;
            pintado = "";
            Cambio();
        }

        foreach (var c in celdas)
        {
            bool encima = c.Caja.Contains(punto);
            if (encima == c.Encima) continue;
            c.Encima = encima;
            ((SolidColorBrush)c.Marca.Background).BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Velo(c.Id == activa && activa != "", encima), TimeSpan.FromMilliseconds(120)));
        }
        // Solo se mira deprisa cuando el ratón anda por la barra
        var ritmo = TimeSpan.FromMilliseconds(dentro || arrastrando ? 35 : 150);
        if (reloj.Interval != ritmo) reloj.Interval = ritmo;
    }

    [StructLayout(LayoutKind.Sequential)] struct DatosRaton { public Win32.Punto Donde; public int Datos, Marcas; public uint Hora; public IntPtr Extra; }
    delegate IntPtr PorRaton(int n, IntPtr que, IntPtr datos);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int cual, PorRaton f, IntPtr modulo, int hilo);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr que, IntPtr datos);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string s);
    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Win32.Punto p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int cual);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h);
}

// Qué aplicación es una ventana y qué icono tiene una aplicación
static class Aplicacion
{
    // Con el mismo formato que usa la barra: "Appid: ...". Vacío si no se sabe
    public static string DeVentana(IntPtr h)
    {
        string id = DePropiedades(h);
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        if (id == "")
        {
            var proceso = OpenProcess(0x1000, false, pid);
            if (proceso != IntPtr.Zero)
            {
                int n = 260;
                var s = new StringBuilder(n);
                if (GetApplicationUserModelId(proceso, ref n, s) == 0) id = s.ToString();
                CloseHandle(proceso);
            }
        }
        if (id == "")
        {
            var clase = new StringBuilder(64);
            Win32.GetClassName(h, clase, 64);
            if (clase.ToString() == "CabinetWClass") id = "Microsoft.Windows.Explorer";
        }
        return id == "" ? "" : "Appid: " + id;
    }

    // La última ventana que se usó de ese programa, en este escritorio. Cero si no tiene o no se sabe cuál es
    public static IntPtr Delante(string id)
    {
        var hallada = IntPtr.Zero;
        if (!id.StartsWith("Appid: ")) return hallada;
        Win32.EnumWindows((h, l) =>
        {
            if (!Win32.IsWindowVisible(h) || !IsWindowEnabled(h) || Win32.Tapada(h) || (Win32.GetWindowLong(h, -20) & 0x08000080) != 0 || DeVentana(h) != id) return true;
            hallada = h; // van de delante a atrás
            return false;
        }, IntPtr.Zero);
        return hallada;
    }

    // Como pulsar su X: el programa puede preguntar si se guarda
    public static void Cerrar(IntPtr h) { PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }

    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    // Trae su ventana si ya está abierto; si no, lo abre
    public static void Abrir(string id)
    {
        if (!id.StartsWith("Appid: ")) return;
        var hallada = IntPtr.Zero;
        Win32.EnumWindows((h, l) =>
        {
            if (!Win32.IsWindowVisible(h) || DeVentana(h) != id) return true;
            hallada = h; // van de delante a atrás: la primera es la última que se usó
            return false;
        }, IntPtr.Zero);
        if (hallada == IntPtr.Zero) { System.Diagnostics.Process.Start("explorer.exe", "\"shell:AppsFolder\\" + id.Substring(7).Replace("\"", "") + "\""); return; }
        if (Win32.IsIconic(hallada)) ShowWindow(hallada, 9);
        Win32.SetForegroundWindow(hallada);
    }

    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int como);

    static string DePropiedades(IntPtr h)
    {
        IPropertyStore almacen = null;
        var valor = new Variante();
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreForWindow(h, ref iid, out almacen) != 0) return "";
            var clave = new Clave { Grupo = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Numero = 5 };
            if (almacen.GetValue(ref clave, out valor) != 0 || valor.Tipo != 31) return "";
            return Marshal.PtrToStringUni(valor.Dato) ?? "";
        }
        finally
        {
            PropVariantClear(ref valor);
            if (almacen != null) Marshal.ReleaseComObject(almacen);
        }
    }

    public static ImageSource Icono(string id, string nombre, int lado)
    {
        return Leer(@"shell:AppsFolder\" + id, lado) ?? (id.Contains(@":\") ? Leer(id, lado) : null) ?? DeAccesoDirecto(nombre, lado);
    }

    // Los accesos directos anclados a mano tienen un identificador inventado por Windows: se buscan por el nombre
    static ImageSource DeAccesoDirecto(string nombre, int lado)
    {
        var carpeta = Environment.ExpandEnvironmentVariables(@"%APPDATA%\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        if (!System.IO.Directory.Exists(carpeta)) return null;
        var acceso = System.IO.Directory.GetFiles(carpeta, "*.lnk")
            .Where(a => nombre.StartsWith(System.IO.Path.GetFileNameWithoutExtension(a), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.Length).FirstOrDefault();
        return acceso == null ? null : Leer(acceso, lado);
    }

    static ImageSource Leer(string ruta, int lado)
    {
        IShellItemImageFactory fabrica = null;
        IntPtr mapa = IntPtr.Zero, dc = IntPtr.Zero;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(ruta, IntPtr.Zero, ref iid, out fabrica) != 0) return null;
            if (fabrica.GetImage(new Medida { X = lado, Y = lado }, 4, out mapa) != 0) return null; // 4: el icono, no una miniatura
            Mapa m;
            if (GetObject(mapa, Marshal.SizeOf(typeof(Mapa)), out m) == 0 || m.Bits != 32) return null;

            var cabecera = new Cabecera { Tamano = 40, Ancho = m.Ancho, Alto = -m.Alto, Planos = 1, Bits = 32 };
            var px = new byte[m.Ancho * m.Alto * 4];
            dc = Win32.CreateCompatibleDC(IntPtr.Zero);
            if (GetDIBits(dc, mapa, 0, (uint)m.Alto, px, ref cabecera, 0) == 0) return null;
            // Los iconos antiguos vienen sin transparencia: todo a cero
            // y algunos traen el color sin multiplicar por la transparencia, que dejaría los bordes dentados
            bool conAlfa = false, suelto = false;
            for (int i = 0; i < px.Length; i += 4)
            {
                conAlfa |= px[i + 3] != 0;
                suelto |= Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])) > px[i + 3];
            }
            var img = BitmapSource.Create(m.Ancho, m.Alto, 96, 96, !conAlfa ? PixelFormats.Bgr32 : suelto ? PixelFormats.Bgra32 : PixelFormats.Pbgra32, null, px, m.Ancho * 4);
            img.Freeze();
            return img;
        }
        finally
        {
            if (dc != IntPtr.Zero) Win32.DeleteDC(dc);
            if (mapa != IntPtr.Zero) Win32.DeleteObject(mapa);
            if (fabrica != null) Marshal.ReleaseComObject(fabrica);
        }
    }

    [StructLayout(LayoutKind.Sequential)] struct Medida { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Mapa { public int Tipo, Ancho, Alto, Paso; public ushort Planos, Bits; public IntPtr Datos; }
    [StructLayout(LayoutKind.Sequential)]
    struct Cabecera { public uint Tamano; public int Ancho, Alto; public ushort Planos, Bits; public uint Compresion, Peso; public int Px, Py; public uint Usados, Importantes, Relleno; }
    [StructLayout(LayoutKind.Sequential)] struct Clave { public Guid Grupo; public uint Numero; }
    [StructLayout(LayoutKind.Sequential)] struct Variante { public ushort Tipo, A, B, C; public IntPtr Dato, Dato2; }

    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(Medida m, int opciones, out IntPtr mapa); }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int GetAt(uint i, out Clave c);
        [PreserveSig] int GetValue(ref Clave c, out Variante v);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string ruta, IntPtr ctx, ref Guid iid, out IShellItemImageFactory f);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore s);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variante v);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int acceso, bool hereda, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr proceso, ref int n, StringBuilder s);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int GetObject(IntPtr h, int n, out Mapa m);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr mapa, uint desde, uint lineas, byte[] px, ref Cabecera c, uint uso);
}
