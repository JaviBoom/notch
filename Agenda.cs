using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

class Cita { public DateTime Inicio; public bool TodoElDia; public string Titulo; }

// Lee un calendario en formato iCal, el que dan Google y Outlook.
// ponytail: no entiende BYSETPOS ("el último día laborable")
static class Agenda
{
    class Suceso
    {
        public string Id = "", Regla, Titulo = Idioma.Tr("(Sin título)");
        public DateTime? Inicio, Sustituye; // Sustituye: es un cambio en un solo día de una cita que se repite
        public TimeZoneInfo Zona; // en la que está escrito Inicio; null si ya es la del PC
        public bool TodoElDia, Cancelado;
        public readonly HashSet<DateTime> Salvo = new HashSet<DateTime>();
    }

    public static List<Cita> Leer(string ics, DateTime desde, DateTime hasta)
    {
        var todos = new List<Suceso>();
        Suceso s = null;
        int dentro = 0; // los avisos van dentro de la cita y tienen sus propios datos
        foreach (var linea in Regex.Replace(ics, @"\r?\n[ \t]", "").Split('\n').Select(l => l.TrimEnd('\r')))
        {
            if (linea == "BEGIN:VEVENT") { s = new Suceso(); dentro = 0; continue; }
            if (s == null) continue;
            if (linea == "END:VEVENT") { if (s.Inicio != null) todos.Add(s); s = null; continue; }
            if (linea.StartsWith("BEGIN:")) dentro++;
            else if (linea.StartsWith("END:")) dentro--;
            if (dentro > 0) continue;
            var m = Regex.Match(linea, "^([A-Z-]+)((?:;[^:\";]+(?:\"[^\"]*\")?)*):(.*)$");
            if (!m.Success) continue;
            string valor = m.Groups[3].Value, zona = Regex.Match(m.Groups[2].Value, "TZID=\"?([^\";]+)").Groups[1].Value;
            switch (m.Groups[1].Value)
            {
                case "UID": s.Id = valor; break;
                case "SUMMARY": if (valor != "") s.Titulo = Regex.Replace(valor, @"\\(.)", x => x.Groups[1].Value.ToLower() == "n" ? " " : x.Groups[1].Value); break;
                case "STATUS": s.Cancelado = valor == "CANCELLED"; break;
                case "RRULE": s.Regla = valor; break;
                case "DTSTART": s.Inicio = Fecha(valor); s.TodoElDia = valor.Length == 8; s.Zona = s.TodoElDia || valor.EndsWith("Z") ? null : Zona(zona); break;
                case "RECURRENCE-ID": s.Sustituye = Fecha(valor); if (s.Sustituye != null) s.Sustituye = Aqui(s.Sustituye.Value, valor.EndsWith("Z") ? null : Zona(zona)); break;
                case "EXDATE": foreach (var f in valor.Split(',').Select(Fecha)) if (f != null) s.Salvo.Add(Aqui(f.Value, valor.EndsWith("Z") ? null : Zona(zona))); break;
            }
        }
        var cambios = new HashSet<string>(todos.Where(x => x.Sustituye != null).Select(x => x.Id + x.Sustituye.Value.Ticks));
        return todos.Where(x => !x.Cancelado)
            .SelectMany(x => Repetida(x, hasta.AddDays(2)).Select(f => Aqui(f, x.Zona)).Where(f => f >= desde && f < hasta && !x.Salvo.Contains(f) && (x.Sustituye != null || !cambios.Contains(x.Id + f.Ticks)))
                .Select(f => new Cita { Inicio = f, TodoElDia = x.TodoElDia, Titulo = x.Titulo }))
            .OrderBy(c => c.Inicio).ToList();
    }

    static DateTime? Fecha(string v)
    {
        DateTime f;
        if (!DateTime.TryParseExact(v.TrimEnd('Z'), new[] { "yyyyMMdd", "yyyyMMdd'T'HHmmss" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out f)) return null;
        return v.EndsWith("Z") ? DateTime.SpecifyKind(f, DateTimeKind.Utc).ToLocalTime() : f;
    }

    [DllImport("icu.dll", CharSet = CharSet.Unicode)] static extern int ucal_getWindowsTimeZoneID(string id, int largo, StringBuilder windows, int cabe, out int error);

    // Google escribe "America/New_York" y Outlook "Eastern Standard Time": .NET solo conoce los segundos. null: la del PC o una desconocida
    static TimeZoneInfo Zona(string id)
    {
        if (id == "") return null;
        try
        {
            var windows = new StringBuilder(128);
            int error;
            ucal_getWindowsTimeZoneID(id, -1, windows, windows.Capacity, out error);
            var zona = TimeZoneInfo.FindSystemTimeZoneById(windows.Length > 0 ? windows.ToString() : id);
            return zona.Id == TimeZoneInfo.Local.Id ? null : zona;
        }
        catch (Exception) { return null; }
    }

    // A la hora del PC. La hora que se salta al entrar el verano no existe: vale la siguiente
    static DateTime Aqui(DateTime f, TimeZoneInfo zona)
    {
        return zona == null ? f : TimeZoneInfo.ConvertTime(zona.IsInvalidTime(f) ? f.AddHours(1) : f, zona, TimeZoneInfo.Local);
    }

    // Una regla mal escrita deja fuera esa cita, no el calendario entero
    static List<DateTime> Repetida(Suceso s, DateTime hasta)
    {
        try { return Veces(s, hasta).ToList(); }
        catch (FormatException) { return new List<DateTime>(); }
        catch (OverflowException) { return new List<DateTime>(); }
    }

    // Día a día desde la primera vez: es lo más simple y sale bien la cuenta de repeticiones
    static IEnumerable<DateTime> Veces(Suceso s, DateTime hasta)
    {
        var inicio = s.Inicio.Value;
        if (s.Regla == null || s.Sustituye != null) { yield return inicio; yield break; }
        var regla = s.Regla.Split(';').Select(p => p.Split('=')).Where(p => p.Length == 2).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1]);
        string v;
        int cada = regla.TryGetValue("INTERVAL", out v) ? Math.Max(1, int.Parse(v)) : 1, quedan = regla.TryGetValue("COUNT", out v) ? int.Parse(v) : int.MaxValue;
        DateTime? fin = regla.TryGetValue("UNTIL", out v) ? Fecha(v) : null;
        if (fin != null && s.Zona != null && v.EndsWith("Z")) fin = TimeZoneInfo.ConvertTime(fin.Value, s.Zona);
        if (fin != null && v.Length == 8) fin = fin.Value.AddDays(1).AddTicks(-1); // ese día entra entero
        var dias = regla.TryGetValue("BYDAY", out v) ? v.Split(',') : new string[0];
        var numeros = regla.TryGetValue("BYMONTHDAY", out v) ? v.Split(',').Select(int.Parse).ToArray() : new int[0];
        string cuando = regla.TryGetValue("FREQ", out v) ? v : "";
        for (var f = inicio; f < hasta && quedan > 0 && (fin == null || f <= fin); f = f.AddDays(1))
            if (Toca(f.Date, inicio.Date, cuando, cada, dias, numeros)) { quedan--; yield return f; }
    }

    static bool Toca(DateTime d, DateTime inicio, string cuando, int cada, string[] dias, int[] numeros)
    {
        int meses = (d.Year - inicio.Year) * 12 + d.Month - inicio.Month, delMes = DateTime.DaysInMonth(d.Year, d.Month);
        bool porDia = dias.Any(x => EsDia(x, d, delMes));
        switch (cuando)
        {
            case "DAILY": return (d - inicio).Days % cada == 0 && (dias.Length == 0 || porDia);
            case "WEEKLY": return (Lunes(d) - Lunes(inicio)).Days / 7 % cada == 0 && (dias.Length == 0 ? d.DayOfWeek == inicio.DayOfWeek : porDia);
            case "MONTHLY": return meses % cada == 0 && (dias.Length > 0 ? porDia : numeros.Length > 0 ? numeros.Contains(d.Day) || numeros.Contains(d.Day - delMes - 1) : d.Day == inicio.Day);
            case "YEARLY": return meses % 12 == 0 && meses / 12 % cada == 0 && (dias.Length > 0 ? porDia : d.Day == inicio.Day);
            default: return d == inicio;
        }
    }

    // "WE": miércoles. "3WE": el tercero del mes. "-1FR": el último viernes
    static bool EsDia(string x, DateTime d, int delMes)
    {
        if (x.Length < 2 || x.Substring(x.Length - 2) != d.ToString("ddd", CultureInfo.InvariantCulture).Substring(0, 2).ToUpperInvariant()) return false;
        int n = x.Length == 2 ? 0 : int.Parse(x.Substring(0, x.Length - 2), CultureInfo.InvariantCulture);
        return n == 0 || n == (d.Day - 1) / 7 + 1 || -n == (delMes - d.Day) / 7 + 1;
    }

    static DateTime Lunes(DateTime d) { return d.AddDays(-(((int)d.DayOfWeek + 6) % 7)); }

    public static bool Prueba()
    {
        Func<string, string> cita = x => "BEGIN:VEVENT\r\n" + x + "\r\nEND:VEVENT\r\n";
        string ics = cita("UID:a\r\nDTSTART;TZID=Europe/Madrid:20261201T090000\r\nRRULE:FREQ=WEEKLY;BYDAY=TU,TH;UNTIL=20261217T230000Z\r\nEXDATE;TZID=Europe/Madrid:20261208T090000\r\nSUMMARY:C\\, uno\r\nBEGIN:VALARM\r\nSUMMARY:no\r\nEND:VALARM")
            + cita("UID:a\r\nRECURRENCE-ID;TZID=Europe/Madrid:20261210T090000\r\nDTSTART;TZID=Europe/Madrid:20261211T100000\r\nSUMMARY:Movi\r\n da")
            + cita("UID:b\r\nDTSTART;VALUE=DATE:20200131\r\nRRULE:FREQ=MONTHLY;BYDAY=-1TH\r\nSUMMARY:Ultimo")
            + cita("UID:c\r\nDTSTART:20261202T080000Z\r\nRRULE:FREQ=DAILY;INTERVAL=2;COUNT=2\r\nSUMMARY:Dos")
            + cita("UID:d\r\nDTSTART;VALUE=DATE:20261205\r\nSTATUS:CANCELLED\r\nSUMMARY:Nada")
            + cita("UID:e\r\nDTSTART:20261203T080000Z\r\nRRULE:FREQ=DAILY;COUNT=x\r\nSUMMARY:Rota")
            + cita("UID:f\r\nDTSTART;TZID=Asia/Tokyo:20261202T050000\r\nRRULE:FREQ=DAILY;UNTIL=20261203T200000Z\r\nEXDATE;TZID=Tokyo Standard Time:20261203T050000\r\nSUMMARY:Tokio");
        string sale = string.Join(" ", Leer(ics, new DateTime(2026, 12, 1), new DateTime(2027, 1, 1)).Select(c => c.Inicio.Day + c.Titulo));
        return sale == "1C, uno 1Tokio 2Dos 3C, uno 3Tokio 4Dos 11Movida 15C, uno 17C, uno 31Ultimo";
    }
}

partial class Notch
{
    static readonly HttpClient webAgenda = new HttpClient { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 20000000 };
    List<Cita> citas = new List<Cita>();
    readonly HashSet<string> citasAvisadas = new HashSet<string>();
    DateTime agendaLeida;
    bool leyendoAgenda;

    static string EnlaceAgenda() { return Registry.GetValue(ClaveNotch, "Agenda", null) as string ?? ""; }

    static bool EsAgenda(string enlace)
    {
        Uri u;
        return Uri.TryCreate(enlace, UriKind.Absolute, out u) && u.Scheme == "https" && u.AbsolutePath.EndsWith(".ics");
    }

    // Vacío lo quita
    void PonerAgenda(string enlace)
    {
        Registry.SetValue(ClaveNotch, "Agenda", enlace);
        citas = new List<Cita>();
        PintarCitas();
        if (ajustes != null) Aj<Button>("QuitarAgenda").IsEnabled = enlace != "";
        LeerAgenda(true);
    }

    async void LeerAgenda(bool contarlo)
    {
        string enlace = EnlaceAgenda();
        if (enlace == "" || leyendoAgenda) return;
        leyendoAgenda = true;
        agendaLeida = DateTime.Now; // si falla, se espera igual: queda lo último que se leyó
        try
        {
            string ics = await webAgenda.GetStringAsync(enlace);
            var hoy = DateTime.Today;
            var leidas = await Task.Run(() => Agenda.Leer(ics, hoy.AddDays(-31), hoy.AddDays(120)));
            if (enlace != EnlaceAgenda()) return; // lo han quitado mientras tanto
            citas = leidas;
            PintarCitas();
            if (contarlo) Contar(Idioma.Tr("Calendario puesto: ") + citas.Count(c => c.Inicio >= hoy) + Idioma.Tr(" citas en los próximos 4 meses"));
        }
        catch (Exception) { if (contarlo && enlace == EnlaceAgenda()) Contar(Idioma.Tr("No se puede leer el calendario. Mira el enlace o la conexión")); }
        finally { leyendoAgenda = false; }
        if (enlace != EnlaceAgenda()) LeerAgenda(true); // lo han cambiado mientras se leía el otro
    }

    void TicAgenda()
    {
        if (DateTime.Now - agendaLeida > TimeSpan.FromMinutes(animar ? 15 : 30)) LeerAgenda(false);
        var ahora = DateTime.Now;
        var pronto = citas.FirstOrDefault(c => !c.TodoElDia && c.Inicio > ahora && c.Inicio - ahora <= TimeSpan.FromMinutes(15) && !citasAvisadas.Contains(c.Inicio.Ticks + c.Titulo));
        if (pronto != null && Avisar("cita", "\uE787", pronto.Titulo, Idioma.Tr("En ") + Math.Ceiling((pronto.Inicio - ahora).TotalMinutes) + Idioma.Tr(" min, a las ") + pronto.Inicio.ToString("H:mm", Es), -1, null, 8)) citasAvisadas.Add(pronto.Inicio.Ticks + pronto.Titulo);
    }

    // Las cuatro próximas y, si no está entre ellas, el próximo examen
    static List<Cita> Proximas(List<Cita> todas, DateTime ahora)
    {
        var quedan = todas.Where(c => c.TodoElDia ? c.Inicio >= ahora.Date : c.Inicio > ahora.AddMinutes(-15)).ToList();
        var examen = quedan.FirstOrDefault(c => Regex.IsMatch(c.Titulo, @"\b(examen|parcial|exam|midterm)\b", RegexOptions.IgnoreCase));
        return quedan.Take(4).Union(examen == null ? new Cita[0] : new[] { examen }).ToList();
    }

    static bool PruebaProximas()
    {
        var ahora = new DateTime(2026, 12, 22, 10, 0, 0);
        var c = new[] { "Examen viejo", "a", "b", "c", "d", "e", "Examen PA", "Examen SD" }.Select((t, i) => new Cita { Titulo = t, Inicio = ahora.AddDays(i - 0.5) }).ToList();
        return string.Join(" ", Proximas(c, ahora).Select(x => x.Titulo)) == "a b c d Examen PA";
    }

    void PintarCitas()
    {
        mesPintado = null;
        PintarMes();
        var ahora = DateTime.Now;
        var lista = El<StackPanel>("Citas");
        lista.Children.Clear();
        foreach (var c in Proximas(citas, ahora))
        {
            int faltan = (c.Inicio.Date - ahora.Date).Days;
            string dia = faltan == 0 ? Idioma.Tr("Hoy") : faltan == 1 ? Idioma.Tr("Mañana") : c.Inicio.ToString("ddd d MMM", Es).Replace(".", "") + ", " + faltan + Idioma.Tr(" días");
            var fila = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var cuando = new TextBlock { Text = dia + (c.TodoElDia ? "" : ", " + c.Inicio.ToString("H:mm", Es)), FontSize = 12, Foreground = Gris, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(cuando, Dock.Right);
            fila.Children.Add(cuando);
            fila.Children.Add(new TextBlock { Text = c.Titulo, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
            lista.Children.Add(fila);
        }
        Ver("Citas", lista.Children.Count > 0);
    }
}
