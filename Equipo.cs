using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Cuánto trabajan el procesador y la memoria, y quién la ocupa
static class Equipo
{
    public class Programa { public string Proceso, Nombre; public bool SePuedeCerrar; public ImageSource Icono; public double Bytes; }

    public static readonly Color Azul = Color.FromRgb(0x0A, 0x84, 0xFF), Verde = Color.FromRgb(0x30, 0xD1, 0x58), Naranja = Color.FromRgb(0xFF, 0x9F, 0x0A);
    static readonly CultureInfo Es = new CultureInfo("es-ES");
    static long paradoAntes, totalAntes;
    static double ultimo;

    // La media desde la última vez que se preguntó
    public static double Procesador()
    {
        long parado, nucleo, usuario;
        if (!GetSystemTimes(out parado, out nucleo, out usuario)) return ultimo;
        long total = nucleo + usuario; // el del núcleo ya incluye el parado
        // Con menos de 0,2 s el número da saltos
        if (total - totalAntes < 2000000L * Environment.ProcessorCount) return ultimo;
        ultimo = Parte(parado - paradoAntes, total - totalAntes);
        paradoAntes = parado; totalAntes = total;
        return ultimo;
    }

    public static double Parte(long parado, long total) { return total <= 0 ? 0 : Math.Max(0, Math.Min(1, 1 - (double)parado / total)); }

    public static void Memoria(out double total, out double usada)
    {
        var m = new EstadoMemoria { Tamano = Marshal.SizeOf(typeof(EstadoMemoria)) };
        if (!GlobalMemoryStatusEx(ref m)) { total = 1; usada = 0; return; }
        total = m.Total;
        usada = m.Total - m.Libre;
    }

    public static string Gigas(double bytes)
    {
        double g = bytes / (1 << 30);
        return g < 1 ? (bytes / (1 << 20)).ToString("0", Es) + " MB" : g.ToString(g < 100 ? "0.#" : "0", Es) + " GB";
    }

    static readonly Dictionary<string, Programa> vistos = new Dictionary<string, Programa>();

    // Juntos los procesos del mismo programa. Tarda: siempre fuera del hilo que pinta y de uno en uno
    public static List<Programa> Programas(int cuantos)
    {
        var procesos = Process.GetProcesses();
        try
        {
            var lista = new List<Programa>();
            foreach (var g in procesos.GroupBy(p => p.ProcessName).Select(g => new { g.Key, Uno = g.First(), Bytes = g.Sum(p => (double)p.PrivateMemorySize64) }).OrderByDescending(g => g.Bytes).Take(cuantos))
            {
                var visto = DeProceso(g.Key, g.Uno);
                lista.Add(new Programa { Proceso = g.Key, Nombre = visto.Nombre, SePuedeCerrar = visto.SePuedeCerrar, Icono = visto.Icono, Bytes = g.Bytes });
            }
            return lista;
        }
        finally { foreach (var p in procesos) p.Dispose(); }
    }

    public static Programa DeProceso(string nombre, Process p)
    {
        lock (vistos) // lo piden dos paneles, cada uno desde su hilo
        {
            Programa visto;
            if (!vistos.TryGetValue(nombre, out visto)) vistos[nombre] = visto = Conocer(nombre, p);
            return visto;
        }
    }

    static Programa Conocer(string nombre, Process p)
    {
        var hallado = new Programa { Nombre = nombre };
        try
        {
            var ruta = p.MainModule.FileName;
            var descripcion = FileVersionInfo.GetVersionInfo(ruta).FileDescription;
            if (!string.IsNullOrWhiteSpace(descripcion)) hallado.Nombre = descripcion.Trim();
            hallado.SePuedeCerrar = SePuede(nombre, ruta);
            hallado.Icono = Aplicacion.Icono(ruta, nombre, 48);
        }
        catch (Exception) { } // los protegidos no se dejan mirar: se queda el nombre del proceso
        return hallado;
    }

    // Ni lo de Windows, ni esta barra, ni lo que usan otros programas por dentro
    public static bool SePuede(string proceso, string ruta)
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
        return !ruta.StartsWith(windows, StringComparison.OrdinalIgnoreCase) && proceso != "Notch" && proceso != "msedgewebview2";
    }

    // Como pulsar la X de sus ventanas: el programa puede preguntar si se guarda. Devuelve si se ha cerrado del todo
    public static bool Cerrar(string proceso)
    {
        var ids = new HashSet<uint>();
        Mirar(proceso, p => ids.Add((uint)p.Id));
        bool tiene = false;
        Win32.EnumWindows((h, l) =>
        {
            uint id;
            Aplicacion.GetWindowThreadProcessId(h, out id);
            if (ids.Contains(id) && Win32.IsWindowVisible(h)) { tiene = true; PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }
            return true;
        }, IntPtr.Zero);
        for (int i = 0; tiene && i < 20 && Abierto(proceso); i++) System.Threading.Thread.Sleep(250);
        return !Abierto(proceso);
    }

    // Se pierde lo que no esté guardado
    public static void Forzar(string proceso)
    {
        Mirar(proceso, p => { try { p.Kill(); } catch (Exception) { } }); // ya se había cerrado o no se deja
    }

    static bool Abierto(string proceso)
    {
        bool hay = false;
        Mirar(proceso, p => hay = true);
        return hay;
    }

    static void Mirar(string proceso, Action<Process> que)
    {
        foreach (var p in Process.GetProcessesByName(proceso)) using (p) que(p);
    }

    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)]
    struct EstadoMemoria { public int Tamano, Carga; public ulong Total, Libre, TotalPagina, LibrePagina, TotalVirtual, LibreVirtual, Extra; }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long parado, out long nucleo, out long usuario);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref EstadoMemoria m);
}

// Anillos uno dentro de otro, el primero por fuera. Quietos salvo al abrir el panel
class Anillos : FrameworkElement
{
    static readonly DependencyProperty Avance = DependencyProperty.Register("Avance", typeof(double), typeof(Anillos), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
    readonly double grosor, paso;
    readonly Pen[] fondos, trazos;
    double[] valores;

    Pen reflejo;
    Pen Reflejo { get { return reflejo ?? (reflejo = new Pen(new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)), grosor * 0.28) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }); } }

    // paso: cuánto tiene que cambiar un valor para volver a pintar
    public Anillos(double lado, double grosor, double paso, params Color[] colores)
    {
        Width = Height = lado;
        this.grosor = grosor; this.paso = paso;
        VerticalAlignment = VerticalAlignment.Center;
        valores = new double[colores.Length];
        fondos = colores.Select(c => new Pen(new SolidColorBrush(Color.FromArgb(0x40, c.R, c.G, c.B)), grosor)).ToArray();
        trazos = colores.Select(c => new Pen(new SolidColorBrush(c), grosor) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }).ToArray();
    }

    public void Poner(params double[] nuevos)
    {
        var v = nuevos.Select(n => Math.Round(n / paso) * paso).ToArray();
        if (v.SequenceEqual(valores)) return;
        valores = v;
        InvalidateVisual();
    }

    public void Llenar()
    {
        BeginAnimation(Avance, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(700)) { EasingFunction = new QuinticEase(), FillBehavior = FillBehavior.Stop });
    }

    // Desde arriba y en el sentido del reloj
    public static Point Punto(Point centro, double radio, double parte)
    {
        double a = parte * 2 * Math.PI;
        return new Point(centro.X + radio * Math.Sin(a), centro.Y - radio * Math.Cos(a));
    }

    protected override void OnRender(DrawingContext d)
    {
        var centro = new Point(Width / 2, Height / 2);
        for (int i = 0; i < valores.Length; i++)
        {
            double radio = Width / 2 - grosor / 2 - i * grosor * 1.35;
            d.DrawEllipse(null, fondos[i], centro, radio, radio);
            double parte = Math.Min(0.999, valores[i] * (double)GetValue(Avance)); // una vuelta entera no se puede pintar como arco
            if (parte <= 0) continue;
            var arco = new StreamGeometry();
            using (var g = arco.Open())
            {
                g.BeginFigure(Punto(centro, radio, 0), false, false);
                g.ArcTo(Punto(centro, radio, parte), new Size(radio, radio), 0, parte > 0.5, SweepDirection.Clockwise, true, false);
            }
            d.DrawGeometry(null, trazos[i], arco);
            if (Aero.Puesto) d.DrawGeometry(null, Reflejo, arco);
        }
    }
}
