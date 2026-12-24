using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Windows.Data.Json;
using Windows.Devices.Enumeration;
using Windows.Media.Devices;

// Lo que avisa en la isla y los botones sueltos de los paneles
partial class Notch
{
    void PrepararExtras()
    {
        HwndSource.FromHwnd(ventana).AddHook(MensajeDiscos);
        isla.MouseLeftButtonUp += (o, e) => { var que = islaAccion; QuitarIsla(); if (que != null) que(); };
        El<Button>("Encendida").Click += (o, e) => DejarEncendida(encendidaHasta == null);
        El<Button>("Recortar").Click += (o, e) => AbrirWindows("ms-screenclip:");
        VigilarDescargas();
        VigilarUso();
        PrepararMesa();
        if (Puesto("AtajoMicro")) PonerAtajo(true);
        HwndSource.FromHwnd(ventana).AddHook(MensajeAtajo);
        espejo.CierraCentral = Puesto("CierraCentral");
    }

    void TicExtras()
    {
        if (tic % 2 == 0) LeerMayusculas();
        if (tic % 300 == 20) LeerUso(); // por si se escapa algún aviso o el programa se ha cerrado de golpe
        if (tic % 10 == 0 && tic > 20) MirarRecordatorios();
        if (tic % 10 == 0) PintarEncendida();
        if (tic % 50 == 0 && DateTime.Now > proximoTiempo) LeerTiempo();
        if (tic % 3000 == 100) LeerCascos();
        if (tic % 100 == 30) TicAgenda();
        if (tic % 6000 == 600) MirarDisco();
        if (tic % 30 == 0) { LeerLimites(); MirarClaude(); MirarGitHub(); MirarVersion(); }
        if (tic % 10 == 0 && vista == Vista.Red) LeerVelocidad();
    }

    // ---- Micrófono y cámara: Windows apunta en el registro quién los usa; mientras dura, la hora de fin es 0

    HashSet<string> usoAntes;
    const string ClavePermisos = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";

    // El hilo se queda dormido hasta que Windows apunta algo: no gasta nada mientras tanto
    void VigilarUso()
    {
        new Thread(() =>
        {
            using (var k = Registry.CurrentUser.OpenSubKey(ClavePermisos))
                while (k != null && RegNotifyChangeKeyValue(k.Handle, true, 5, IntPtr.Zero, false) == 0) // 5: claves y valores
                {
                    Thread.Sleep(200); // apunta varias cosas seguidas
                    win.Dispatcher.BeginInvoke(new Action(LeerUso));
                }
        }) { IsBackground = true }.Start();
    }

    bool PonerAtajo(bool si) { return si ? RegisterHotKey(ventana, 1, 0x4003, 0x4D) : UnregisterHotKey(ventana, 1); } // Ctrl+Alt+M, sin repetirse al dejarlo pulsado

    IntPtr MensajeAtajo(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool hecho)
    {
        if (msg != 0x0312 || w.ToInt32() != 1) return IntPtr.Zero;
        hecho = true;
        bool? mudo = CambiarMicrofono();
        if (mudo == null) Avisar("micro", "\uE720", Idioma.Tr("No hay micrófono"), null, -1, null, 2.8);
        // A pantalla completa no hay aviso: grave es silenciado y agudo, activado
        else if (!Avisar("micro", mudo.Value ? "\uEC54" : "\uE720", Idioma.Tr("Micrófono"), mudo.Value ? Idioma.Tr("Silenciado") : Idioma.Tr("Activado"), -1, null, 1.8)) Task.Run(() => Console.Beep(mudo.Value ? 330 : 660, 120));
        return IntPtr.Zero;
    }

    // Devuelve si queda silenciado, o null si no hay micrófono
    bool? CambiarMicrofono()
    {
        bool? queda = null;
        Audio.Usar(v => { bool m; v.GetMute(out m); v.SetMute(!m, Guid.Empty); queda = !m; }, 1);
        LeerMicrofono();
        return queda;
    }

    async void LeerUso()
    {
        var uso = await Task.Run(() => Usando("microphone").Select(p => Idioma.Tr("Micrófono: ") + p).Concat(Usando("webcam").Select(p => Idioma.Tr("Cámara: ") + p)).ToList());
        var antes = usoAntes;
        usoAntes = new HashSet<string>(uso);
        if (antes != null && antes.SetEquals(usoAntes)) return;
        Ver("PuntoUso", uso.Count > 0);
        bool camara = uso.Any(u => u.StartsWith(Idioma.Tr("Cámara")));
        El<System.Windows.Shapes.Ellipse>("PuntoUso").Fill = new System.Windows.Media.SolidColorBrush(camara ? Equipo.Verde : Equipo.Naranja);
        Escribir("EnUso", string.Join("\n", uso));
        var nuevo = antes == null ? null : uso.LastOrDefault(u => !antes.Contains(u));
        if (nuevo == null) return;
        bool esCamara = nuevo.StartsWith(Idioma.Tr("Cámara"));
        Avisar("uso", esCamara ? "\uE722" : "\uE720", nuevo.Substring(nuevo.IndexOf(": ") + 2), esCamara ? Idioma.Tr("Usa la cámara") : Idioma.Tr("Usa el micrófono"), -1, null, 2.8);
    }

    static List<string> Usando(string que)
    {
        var lista = new List<string>();
        using (var raiz = Registry.CurrentUser.OpenSubKey(ClavePermisos + "\\" + que))
        {
            if (raiz == null) return lista;
            foreach (var paquete in raiz.GetSubKeyNames().Where(n => n != "NonPackaged" && Abierta(raiz, n)))
                lista.Add(Regex.Replace(paquete, @"^.*\.|_[^_]*$", ""));
            using (var sueltos = raiz.OpenSubKey("NonPackaged"))
                foreach (var n in sueltos == null ? new string[0] : sueltos.GetSubKeyNames().Where(n => Abierta(sueltos, n)).ToArray())
                {
                    string ruta = n.Replace('#', '\\'), proceso = Path.GetFileNameWithoutExtension(ruta);
                    // Si el programa se cerró de golpe, la hora de fin se queda a 0 para siempre
                    var vivos = Process.GetProcessesByName(proceso);
                    foreach (var p in vivos) p.Dispose();
                    if (vivos.Length == 0) continue;
                    string nombre = null;
                    try { nombre = FileVersionInfo.GetVersionInfo(ruta).FileDescription; } catch (Exception) { } // sin permiso o ya no está
                    lista.Add(string.IsNullOrWhiteSpace(nombre) ? proceso : nombre.Trim());
                }
        }
        return lista.Distinct().ToList();
    }

    static bool Abierta(RegistryKey madre, string nombre)
    {
        using (var k = madre.OpenSubKey(nombre))
            return k != null && k.GetValue("LastUsedTimeStart") is long && (long)k.GetValue("LastUsedTimeStart") != 0 && k.GetValue("LastUsedTimeStop") is long && (long)k.GetValue("LastUsedTimeStop") == 0;
    }

    // ---- Descargas: el navegador usa un nombre provisional y lo cambia al acabar

    FileSystemWatcher descargas; // guardado aquí para que .NET no lo recoja

    void VigilarDescargas()
    {
        try
        {
            var carpeta = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}", null) as string
                ?? Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\Downloads");
            descargas = new FileSystemWatcher(carpeta) { NotifyFilter = NotifyFilters.FileName };
            descargas.Renamed += (o, e) =>
            {
                if (!EsProvisional(e.OldFullPath) || EsProvisional(e.FullPath)) return;
                string ruta = e.FullPath;
                win.Dispatcher.BeginInvoke(new Action(() => Avisar("descarga", "\uE896", Path.GetFileName(ruta), Idioma.Tr("Descargado"), -1, null, 6, () => AbrirDescarga(ruta))));
            };
            descargas.EnableRaisingEvents = true;
        }
        catch (Exception) { } // la carpeta no existe o está en un disco que no está puesto: sin este aviso
    }

    static bool EsProvisional(string ruta) { return Regex.IsMatch(ruta, @"\.(crdownload|part|tmp|opdownload)$", RegexOptions.IgnoreCase); }

    // Solo documentos, imágenes y similares se abren de un clic. Lo demás, como los programas, se enseña en su carpeta
    static bool SeAbre(string ruta) { return Regex.IsMatch(ruta, @"\.(pdf|txt|csv|docx|xlsx|pptx|odt|png|jpe?g|gif|webp|mp3|mp4|zip)$", RegexOptions.IgnoreCase); }

    static void AbrirDescarga(string ruta)
    {
        try
        {
            if (SeAbre(ruta) && File.Exists(ruta)) Process.Start(ruta);
            else Process.Start("explorer.exe", "/select,\"" + ruta + "\"");
        }
        catch (System.ComponentModel.Win32Exception) { Process.Start("explorer.exe", "/select,\"" + ruta + "\""); } // no hay programa para abrirlo
    }

    // ---- USB. ponytail: solo los que Windows da como extraíbles; un disco duro externo sale como fijo y no se ve aquí

    readonly HashSet<string> expulsando = new HashSet<string>();

    IntPtr MensajeDiscos(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool hecho)
    {
        int que = msg == 0x219 ? w.ToInt32() : 0;
        if ((que != 0x8000 && que != 0x8004) || l == IntPtr.Zero || Marshal.ReadInt32(l, 4) != 2) return IntPtr.Zero; // puesto, quitado; 2: es un volumen
        int mascara = Marshal.ReadInt32(l, 12);
        for (int i = 0; i < 26; i++)
            if ((mascara >> i & 1) == 1) CambioUsb((char)('A' + i) + ":\\", que == 0x8000);
        return IntPtr.Zero;
    }

    async void CambioUsb(string letra, bool puesto)
    {
        if (puesto)
        {
            var d = (await Task.Run(() => Usb())).FirstOrDefault(x => x.Letra == letra);
            if (d != null) Avisar("usb", "\uE88E", d.Nombre, Equipo.Gigas(d.Libre) + Idioma.Tr(" libres de ") + Equipo.Gigas(d.Total), -1, null, 5, () => Process.Start("explorer.exe", letra));
        }
        else if (expulsando.Remove(letra)) Avisar("usb", "\uE88E", Idioma.Tr("Ya puedes quitar el USB"), null, -1, null, 4);
        if (vista == Vista.Equipo) PintarUsb();
    }

    class Extraible { public string Letra, Nombre; public long Libre, Total; }

    static List<Extraible> Usb()
    {
        var lista = new List<Extraible>();
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable))
            try { if (d.IsReady) lista.Add(new Extraible { Letra = d.Name, Nombre = (d.VolumeLabel == "" ? "USB" : d.VolumeLabel) + " (" + d.Name.Substring(0, 2) + ")", Libre = d.TotalFreeSpace, Total = d.TotalSize }); }
            catch (IOException) { } // lo han quitado mientras se leía
            catch (UnauthorizedAccessException) { } // cifrado sin abrir
        return lista;
    }

    async void PintarUsb()
    {
        var todos = await Task.Run(() => Usb());
        var filas = El<StackPanel>("Discos");
        filas.Children.Clear();
        foreach (var uno in todos)
        {
            var d = uno;
            var fila = new DockPanel { Height = 28 };
            var fuera = new Button { Style = (Style)win.FindResource("Texto"), Content = expulsando.Contains(d.Letra) ? Idioma.Tr("Expulsando") : Idioma.Tr("Expulsar"), IsEnabled = !expulsando.Contains(d.Letra), FontSize = 12, Height = 22 };
            fuera.Click += (o, e) => Expulsar(d.Letra);
            DockPanel.SetDock(fuera, Dock.Right);
            fila.Children.Add(fuera);
            var libre = new TextBlock { Text = Equipo.Gigas(d.Libre) + Idioma.Tr(" libres"), FontSize = 12, Foreground = Gris, Margin = new Thickness(10, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(libre, Dock.Right);
            fila.Children.Add(libre);
            fila.Children.Add(new TextBlock { Text = d.Nombre, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            filas.Children.Add(fila);
        }
    }

    // Lo mismo que "Expulsar" en el Explorador. Va en su propio hilo porque Windows tarda y ese hilo no se puede cerrar hasta que acabe
    void Expulsar(string letra)
    {
        if (!expulsando.Add(letra)) return;
        PintarUsb();
        var hilo = new Thread(() =>
        {
            try
            {
                var tipo = Type.GetTypeFromProgID("Shell.Application");
                PedirExpulsion(tipo, letra);
                Thread.Sleep(6000);
            }
            catch (Exception) { } // ya no estaba
            win.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!expulsando.Remove(letra)) return; // se quitó bien
                Avisar("usb", "\uE88E", Idioma.Tr("No se puede quitar todavía"), Idioma.Tr("Algún programa lo está usando"), -1, null, 4);
                if (vista == Vista.Equipo) PintarUsb();
            }));
        }) { IsBackground = true };
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
    }

    static void PedirExpulsion(Type tipo, string letra)
    {
        Func<object, string, object[], object> llamar = (o, que, con) => o.GetType().InvokeMember(que, System.Reflection.BindingFlags.InvokeMethod, null, o, con);
        object equipo = llamar(Activator.CreateInstance(tipo), "NameSpace", new object[] { 17 }); // 17: Este equipo
        llamar(llamar(equipo, "ParseName", new object[] { letra }), "InvokeVerb", new object[] { "Eject" });
    }

    // ---- No apagar la pantalla. Se quita sola, para no quedarse sin batería por un olvido

    DateTime? encendidaHasta;

    void DejarEncendida(bool si)
    {
        encendidaHasta = si ? DateTime.Now.AddHours(2) : (DateTime?)null;
        SetThreadExecutionState(si ? 0x80000003 : 0x80000000); // pantalla y equipo. Vale mientras viva este hilo
        PintarEncendida();
    }

    void PintarEncendida()
    {
        if (encendidaHasta != null && DateTime.Now > encendidaHasta) { DejarEncendida(false); return; }
        var b = El<Button>("Encendida");
        b.Content = encendidaHasta == null ? Idioma.Tr("No apagar la pantalla (2 horas)") : Idioma.Tr("Pantalla encendida, quedan ") + Duracion((int)(encendidaHasta.Value - DateTime.Now).TotalSeconds + 59);
        b.Background = encendidaHasta == null ? Apagado : Encendido;
    }

    // ---- Minutos de estudio: uno por día en HKCU\Software\Notch\Estudio

    static void ApuntarEstudio(double minutos)
    {
        if (minutos < 1) return;
        using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Notch\Estudio"))
        {
            string hoy = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            k.SetValue(hoy, (int)(k.GetValue(hoy, 0) as int? ?? 0) + (int)minutos, RegistryValueKind.DWord);
        }
    }

    void PintarEstudiado()
    {
        var dias = new Dictionary<string, int>();
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Notch\Estudio"))
            if (k != null) foreach (var n in k.GetValueNames()) dias[n] = k.GetValue(n) as int? ?? 0;
        int hoy = Estudiado(dias, DateTime.Today, DateTime.Today), semana = Estudiado(dias, DateTime.Today.AddDays(-Hueco(DateTime.Today)), DateTime.Today);
        PintarSemana(dias);
        Escribir("EstudioTotal", semana == 0 ? "" : Idioma.Tr("Hoy ") + Duracion(hoy * 60) + Idioma.Tr(", esta semana ") + Duracion(semana * 60));
    }

    // De lunes a domingo, con el día más largo arriba del todo
    void PintarSemana(Dictionary<string, int> dias)
    {
        var lunes = DateTime.Today.AddDays(-Hueco(DateTime.Today));
        var minutos = Enumerable.Range(0, 7).Select(i => Estudiado(dias, lunes.AddDays(i), lunes.AddDays(i))).ToList();
        var barras = El<StackPanel>("SemanaEstudio");
        barras.Children.Clear();
        for (int i = 0; i < 7; i++)
            barras.Children.Add(new Border
            {
                Width = 6, Height = 3 + 23.0 * minutos[i] / Math.Max(1, minutos.Max()), Margin = new Thickness(2, 0, 2, 0), CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Bottom,
                Background = lunes.AddDays(i) == DateTime.Today ? Encendido : minutos[i] > 0 ? Gris : Apagado,
                ToolTip = Es.DateTimeFormat.GetDayName(lunes.AddDays(i).DayOfWeek) + ", " + (minutos[i] == 0 ? Idioma.Tr("nada") : Duracion(minutos[i] * 60))
            });
        Ver("SemanaEstudio", minutos.Max() > 0);
    }

    // ---- Disco casi lleno: una vez, hasta que se haga sitio

    bool discoAvisado;

    void MirarDisco()
    {
        double libres = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).TotalFreeSpace;
        if (libres > 15e9) discoAvisado = false;
        else if (libres < 10e9 && !discoAvisado) discoAvisado = Avisar("disco", "\uEDA2", Idioma.Tr("Queda poco sitio en el disco"), Equipo.Gigas(libres) + Idioma.Tr(" libres"), -1, null, 8, () => AbrirWindows("ms-settings:storagesense"));
    }

    static int Estudiado(Dictionary<string, int> dias, DateTime desde, DateTime hasta)
    {
        int suma = 0, n;
        for (var d = desde; d <= hasta; d = d.AddDays(1)) if (dias.TryGetValue(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), out n)) suma += n;
        return suma;
    }

    // ---- Batería baja de los cascos por los que suena: una vez, hasta que se cargan

    bool cascosAvisados;

    async void LeerCascos()
    {
        try
        {
            string id = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default);
            if (string.IsNullOrEmpty(id)) return;
            var aparato = await DeviceInformation.CreateFromIdAsync(id).Esperar();
            var suyas = (await Cargas()).Where(c => aparato.Name.Contains(c.Key)).ToList();
            if (suyas.Count == 0) return;
            int carga = suyas[0].Value;
            if (carga > 30) cascosAvisados = false;
            else if (carga <= 20 && !cascosAvisados) cascosAvisados = Avisar("cascos", "\uE7F6", suyas[0].Key, Idioma.Tr("Les queda poca batería"), -1, carga + " %", 5);
        }
        catch (Exception) { } // se han desconectado mientras se leía
    }

    // ---- Bloq Mayús

    bool? mayusculasAntes;

    void LeerMayusculas()
    {
        bool si = (GetKeyState(0x14) & 1) == 1;
        if (mayusculasAntes != null && si != mayusculasAntes) Avisar("mayusculas", "\uE8D2", Idioma.Tr("Mayúsculas"), si ? Idioma.Tr("Activadas") : Idioma.Tr("Desactivadas"), -1, null, 1.6);
        mayusculasAntes = si;
    }

    // ---- El tiempo, de open-meteo.com. Solo si se ha puesto una ciudad

    static string Ciudad { get { return Registry.GetValue(ClaveNotch, "Ciudad", null) as string ?? ""; } }

    DateTime proximoTiempo, ultimoTiempo;

    async void LeerTiempo()
    {
        proximoTiempo = DateTime.Now.AddMinutes(1);
        string ciudad = Ciudad, sitio = Registry.GetValue(ClaveNotch, "Sitio", null) as string;
        if (ciudad == "" || string.IsNullOrEmpty(sitio)) { QuitarTiempo(); return; }
        try
        {
            var o = JsonObject.Parse(await web.GetStringAsync("https://api.open-meteo.com/v1/forecast?" + sitio + "&current=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&minutely_15=precipitation&forecast_minutely_15=5&timezone=auto&forecast_days=7"));
            var ahora = o.GetNamedObject("current");
            var dia = o.GetNamedObject("daily");
            Func<string, string> redondo = n => Math.Round(dia.GetNamedArray(n).GetNumberAt(0)).ToString("0", Es);
            string grados = Math.Round(ahora.GetNamedNumber("temperature_2m")).ToString("0", Es) + "°";
            Escribir("TiempoMini", grados);
            El<Image>("Cielo").Source = Aero.Tiempo(Dibujo((int)ahora.GetNamedNumber("weather_code"), ahora.GetNamedNumber("is_day", 1) == 0));
            Ver("Cielo", true);
            Escribir("Tiempo", ciudad + ", " + grados + "\n" + Cielo((int)ahora.GetNamedNumber("weather_code")) + Idioma.Tr("\nDe ") + redondo("temperature_2m_min") + Idioma.Tr("° a ") + redondo("temperature_2m_max") + Idioma.Tr("°, lluvia ") + redondo("precipitation_probability_max") + " %");
            PintarPrevision(dia);
            ultimoTiempo = DateTime.Now;
            proximoTiempo = DateTime.Now.AddMinutes(30);
            int falta = Lluvia(o.GetNamedObject("minutely_15").GetNamedArray("precipitation").Select(x => x.ValueType == JsonValueType.Number ? x.GetNumber() : 0).ToArray());
            if (falta > 0 && DateTime.Now - lluviaAvisada > TimeSpan.FromHours(3) && Avisar("lluvia", "\uE753", Idioma.Tr("Va a llover"), Idioma.Tr("En menos de ") + (falta == 60 ? Idioma.Tr("una hora") : falta + Idioma.Tr(" minutos")), -1, null, 6)) lluviaAvisada = DateTime.Now;
        }
        catch (Exception) // sin internet: se prueba al minuto, y si el dato es viejo se quita
        {
            if (DateTime.Now - ultimoTiempo > TimeSpan.FromHours(2)) QuitarTiempo();
        }
    }

    void QuitarTiempo() { Escribir("TiempoMini", ""); Escribir("Tiempo", ""); Ver("Prevision", false); Ver("Cielo", false); }

    // La semana: día, dibujo, máxima y mínima, y lo que puede llover si es para tenerlo en cuenta
    void PintarPrevision(JsonObject dias)
    {
        var fila = El<System.Windows.Controls.Primitives.UniformGrid>("Prevision");
        fila.Children.Clear();
        Func<string, int, double> numero = (n, i) => { var v = dias.GetNamedArray(n)[i]; return v.ValueType == JsonValueType.Number ? v.GetNumber() : 0; };
        for (int i = 0; i < dias.GetNamedArray("time").Count; i++)
        {
            var dia = DateTime.ParseExact(dias.GetNamedArray("time").GetStringAt((uint)i), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            int codigo = (int)numero("weather_code", i), lluvia = (int)numero("precipitation_probability_max", i);
            var uno = new StackPanel { ToolTip = Mayuscula(dia.ToString("dddd", Es)) + ": " + Cielo(codigo).ToLower() + Idioma.Tr(", lluvia ") + lluvia + " %" };
            Action<string, double, Brush> poner = (texto, tam, tinta) => uno.Children.Add(new TextBlock { Text = texto, FontSize = tam, Foreground = tinta, HorizontalAlignment = HorizontalAlignment.Center });
            poner(dia == DateTime.Today ? Idioma.Tr("Hoy") : dia.ToString("ddd", Es).Replace(".", ""), 11, Gris);
            uno.Children.Add(new Image { Source = Aero.Tiempo(Dibujo(codigo)), Width = 28, Height = 28, Margin = new Thickness(0, 3, 0, 1) });
            poner(Math.Round(numero("temperature_2m_max", i)) + "°", 13, Brushes.White);
            poner(Math.Round(numero("temperature_2m_min", i)) + "°", 11, Gris);
            poner(lluvia >= 20 ? lluvia + " %" : " ", 10, Ocupado);
            fila.Children.Add(uno);
        }
        Ver("Prevision", true);
    }

    static string Dibujo(int c, bool noche = false)
    {
        return c == 0 ? (noche ? "luna" : "sol") : c <= 2 ? (noche ? "lunaclaros" : "claros") : c == 3 ? "nube" : c <= 48 ? "niebla" : c <= 67 ? "lluvia" : c <= 77 ? "nieve" : c <= 82 ? "lluvia" : c <= 86 ? "nieve" : "tormenta";
    }

    DateTime lluviaAvisada;

    // Lo que cae en cada cuarto de hora, empezando por el que acaba de pasar. Si ya está lloviendo no hay nada que avisar
    static int Lluvia(double[] cuartos)
    {
        return cuartos.Length == 0 || cuartos[0] >= 0.1 ? 0 : 15 * Math.Max(0, Array.FindIndex(cuartos, x => x >= 0.1));
    }

    // Códigos de la Organización Meteorológica Mundial
    static string Cielo(int c)
    {
        return c == 0 ? Idioma.Tr("Despejado") : c <= 2 ? Idioma.Tr("Algunas nubes") : c == 3 ? Idioma.Tr("Nublado") : c <= 48 ? Idioma.Tr("Niebla") : c <= 57 ? Idioma.Tr("Llovizna") : c <= 67 ? Idioma.Tr("Lluvia") : c <= 77 ? Idioma.Tr("Nieve") : c <= 82 ? Idioma.Tr("Chubascos") : c <= 86 ? Idioma.Tr("Nieve") : Idioma.Tr("Tormenta");
    }

    // Con un decimal (unos 10 km) basta: no hace falta mandar el sitio exacto. Vacío la quita
    static bool PonerCiudad(string nombre)
    {
        try
        {
            if (nombre.Trim() == "") { Registry.SetValue(ClaveNotch, "Ciudad", ""); return true; }
            string texto = web.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&language=" + Es.TwoLetterISOLanguageName + "&name=" + Uri.EscapeDataString(nombre)).Result;
            var c = JsonObject.Parse(texto).GetNamedArray("results").GetObjectAt(0);
            Registry.SetValue(ClaveNotch, "Sitio", string.Format(CultureInfo.InvariantCulture, "latitude={0:0.0}&longitude={1:0.0}", c.GetNamedNumber("latitude"), c.GetNamedNumber("longitude")));
            Registry.SetValue(ClaveNotch, "Ciudad", c.GetNamedString("name"));
            return true;
        }
        catch (Exception) { return false; } // sin internet o no existe
    }

    // ---- Versiones nuevas: una pregunta al día a GitHub, solo si se activa. Cada versión se cuenta una vez

    const string Versiones = "https://github.com/JaviBoom/notch/releases/latest";
    static readonly Version Mia = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
    bool conVersiones = Puesto("Versiones");
    DateTime proximaVersion;
    string versionNueva = ""; // encontrada y sin contar todavía

    async void MirarVersion()
    {
        if (!conVersiones) return;
        if (versionNueva != "" && Avisar("version", "\uE896", Idioma.Tr("Hay una versión nueva"), versionNueva + Idioma.Tr(", pulsa para verla"), -1, null, 10, () => Process.Start(Versiones)))
        {
            Registry.SetValue(ClaveNotch, "VersionVista", versionNueva);
            versionNueva = "";
        }
        if (DateTime.Now < proximaVersion) return;
        proximaVersion = DateTime.Now.AddDays(1);
        try
        {
            var pregunta = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, "https://api.github.com/repos/JaviBoom/notch/releases/latest");
            pregunta.Headers.Add("User-Agent", "Notch"); // GitHub no contesta sin él
            using (var r = await web.SendAsync(pregunta))
            {
                string ultima = JsonObject.Parse(await r.EnsureSuccessStatusCode().Content.ReadAsStringAsync()).GetNamedString("tag_name");
                if (conVersiones && EsNueva(ultima, Mia) && ultima != Registry.GetValue(ClaveNotch, "VersionVista", null) as string) versionNueva = ultima;
            }
        }
        catch (Exception) { proximaVersion = DateTime.Now.AddHours(1); } // sin internet
    }

    static bool EsNueva(string etiqueta, Version mia)
    {
        Version v;
        return Version.TryParse(etiqueta.TrimStart('v'), out v) && v > mia;
    }

    // ---- Lo gastado de Claude: la barra de estado de Claude Code deja los límites en un archivo, aquí solo se lee

    static readonly string ArchivoLimites = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "limites.json");
    JsonObject limites;
    DateTime limitesDe;
    bool hayLimites;

    void LeerLimites()
    {
        var de = File.GetLastWriteTimeUtc(ArchivoLimites); // si no existe da una fecha de 1601, no un fallo
        if (de != limitesDe)
        {
            string texto;
            try { texto = File.ReadAllText(ArchivoLimites); }
            catch (IOException) { texto = ""; }
            JsonObject o;
            limites = JsonObject.TryParse(texto, out o) ? o : null;
            limitesDe = de;
        }
        bool horas = PintarLimite("Horas", "five_hour"), semana = PintarLimite("Semana", "seven_day");
        hayLimites = horas || semana;
    }

    bool PintarLimite(string cual, string clave)
    {
        double usado = 0, renueva = 0;
        bool hay = limites != null && limites.ContainsKey(clave) && limites[clave].ValueType == JsonValueType.Object
            && Numero(limites.GetNamedObject(clave), "used_percentage", out usado);
        if (hay) Numero(limites.GetNamedObject(clave), "resets_at", out renueva);
        var ahora = DateTime.Now;
        DateTime? cuando = renueva > 0 ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(renueva).ToLocalTime() : (DateTime?)null;
        int gastado = hay ? Gastado(usado, cuando, ahora) : 0;
        if (hay) AvisarLimite(cual, gastado, cuando);

        El<TextBlock>(cual + "Mini").Text = hay ? gastado + " %" : "–";
        El<TextBlock>(cual + "Valor").Text = hay ? gastado + " %" : "–";
        El<TextBlock>(cual + "Detalle").Text = !hay ? Idioma.Tr("Sin datos") : cuando == null ? "" : cuando <= ahora ? Idioma.Tr("Ya se ha renovado")
            : Idioma.Tr("Se renueva ") + (cuando.Value.Date == ahora.Date ? "" : Idioma.Tr("el ") + cuando.Value.ToString("dddd", Es) + " ") + Idioma.Tr("a las ") + cuando.Value.ToString("H:mm", Es)
                + (cuando - ahora < TimeSpan.FromHours(24) ? Idioma.Tr(", en ") + Duracion((int)(cuando.Value - ahora).TotalSeconds) : "");
        var aviso = gastado >= 90 ? new SolidColorBrush(Pila.Rojo) : gastado >= 75 ? new SolidColorBrush(Equipo.Naranja) : null;
        foreach (var b in new[] { El<Border>(cual + "MiniNivel"), El<Border>(cual + "Nivel") })
        {
            bool mini = b.Name.EndsWith("MiniNivel");
            b.Width = (mini ? 32 : 236) * gastado / 100.0;
            Brush tinta = aviso ?? (mini && (Tono.Claro || !Aero.Puesto) ? Tono.Tinta : (Brush)win.FindResource("Relleno"));
            SolidColorBrush antes = b.Background as SolidColorBrush, liso = tinta as SolidColorBrush;
            if (b.Background != tinta && (antes == null || liso == null || antes.Color != liso.Color)) b.Background = tinta;
        }
        return hay;
    }

    readonly Dictionary<string, int> gastoVisto = new Dictionary<string, int>();

    // Al pasar del 90 % y cuando se renueva después de haber gastado mucho
    void AvisarLimite(string cual, int gastado, DateTime? cuando)
    {
        int antes;
        if (!gastoVisto.TryGetValue(cual, out antes)) antes = gastado; // al arrancar no se cuenta nada
        string que = CambioLimite(antes, gastado), nombre = cual == "Horas" ? Idioma.Tr("Las 5 horas") : Idioma.Tr("La semana");
        string hora = cuando == null ? "" : cuando.Value.ToString(cuando.Value.Date == DateTime.Today ? "H:mm" : "dddd H:mm", Es);
        // Si ahora no se puede enseñar, se deja para la próxima vuelta
        if (que == "mucho" && !Avisar("limite", "\uE7BA", Idioma.Tr("Claude al ") + gastado + " %", nombre + (hora == "" ? "" : (cuando.Value.Date == DateTime.Today ? Idioma.Tr(", hasta las ") : Idioma.Tr(", hasta el ")) + hora), -1, null, 8)) return;
        if (que == "renovado" && !Avisar("limite", "\uE73E", Idioma.Tr("Claude renovado"), nombre + (cual == "Horas" ? Idioma.Tr(", de nuevo enteras") : Idioma.Tr(", de nuevo entera")), -1, null, 8)) return;
        gastoVisto[cual] = gastado;
    }

    static string CambioLimite(int antes, int ahora)
    {
        return antes < 90 && ahora >= 90 ? "mucho" : antes >= 75 && ahora < 25 ? "renovado" : "";
    }

    static bool Numero(JsonObject o, string clave, out double n)
    {
        bool hay = o.ContainsKey(clave) && o[clave].ValueType == JsonValueType.Number;
        n = hay ? o.GetNamedNumber(clave) : 0;
        return hay;
    }

    // Pasada la hora de renovarse vuelve a cero, aunque Claude Code no lo haya contado todavía
    static int Gastado(double usado, DateTime? renueva, DateTime ahora)
    {
        return renueva <= ahora ? 0 : (int)Math.Round(Math.Max(0, Math.Min(100, usado)));
    }

    // ---- Claude ha terminado: Claude Code apunta en el registro de cada sesión cuándo acaba un turno y lo que ha durado

    static readonly string CarpetaClaude = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");
    static readonly TimeSpan TurnoLargo = TimeSpan.FromMinutes(1); // en los cortos todavía se está mirando la terminal
    DateTime claudeVisto = DateTime.UtcNow, claudeMirado = DateTime.UtcNow; // el último turno que se conoce, y hasta cuándo se han mirado los archivos
    readonly List<Turno> porContar = new List<Turno>();
    bool mirandoClaude;

    class Turno { public DateTime Fin; public TimeSpan Dura; public string Titulo; }

    // Claude espera un permiso: lo deja aquí un hook "Notification" de Claude Code, si se ha puesto (está en el README)
    static string ArchivoEspera { get { return Path.Combine(CarpetaMesa, "claude.json"); } } // no "readonly": la carpeta es de otro archivo y puede no estar calculada
    DateTime esperaVista = DateTime.UtcNow;

    void MirarEspera()
    {
        var de = File.GetLastWriteTimeUtc(ArchivoEspera);
        if (de <= esperaVista) return;
        string texto;
        try { texto = File.ReadAllText(ArchivoEspera); }
        catch (IOException) { return; } // se está escribiendo: a la próxima
        if (Avisar("claude", "\uE9CE", Idioma.Tr("Claude te necesita"), QuePide(texto), -1, null, 8)) esperaVista = de;
        else if (DateTime.UtcNow - de > TimeSpan.FromMinutes(2)) esperaVista = de; // no había sitio, y ya es tarde para contarlo
    }

    static string QuePide(string texto)
    {
        JsonObject o;
        if (!JsonObject.TryParse(texto, out o)) return Idioma.Tr("Espera tu respuesta");
        string carpeta = o.ContainsKey("cwd") && o["cwd"].ValueType == JsonValueType.String ? Path.GetFileName(o.GetNamedString("cwd").TrimEnd('\\', '/')) : "";
        return carpeta == "" ? Idioma.Tr("Espera tu permiso") : Idioma.Tr("Espera tu permiso en ") + carpeta;
    }

    async void MirarClaude()
    {
        MirarEspera();
        if (mirandoClaude) return;
        mirandoClaude = true;
        try
        {
            DateTime desde = claudeVisto, mirado = claudeMirado, ahora = DateTime.UtcNow;
            var nuevos = await Task.Run(() => Turnos(desde, mirado));
            claudeMirado = ahora.AddSeconds(-1);
            if (nuevos.Count > 0) claudeVisto = nuevos.Max(x => x.Fin);
            porContar.AddRange(nuevos.Where(x => x.Dura >= TurnoLargo));
            porContar.RemoveAll(x => ahora - x.Fin > TimeSpan.FromMinutes(2)); // no había sitio, y ya es tarde para contarlo
            if (porContar.Count == 0 || islaQue == "claude") return; // de uno en uno
            var t = porContar[0];
            if (Avisar("claude", "\uE73E", Idioma.Tr("Claude ha terminado"), t.Titulo == "" ? Idioma.Tr("Ha tardado ") + Duracion((int)t.Dura.TotalSeconds) : t.Titulo, -1, null, 6)) porContar.RemoveAt(0);
        }
        catch (Exception) { } // no está instalado, o el archivo se está escribiendo: se vuelve a mirar en tres segundos
        finally { mirandoClaude = false; }
    }

    // Los de los subagentes van en carpetas de más adentro y no cuentan
    static List<Turno> Turnos(DateTime desde, DateTime mirado)
    {
        if (!Directory.Exists(CarpetaClaude)) return new List<Turno>();
        return new DirectoryInfo(CarpetaClaude).EnumerateDirectories().SelectMany(d => d.EnumerateFiles("*.jsonl")).Where(f => f.LastWriteTimeUtc > mirado)
            .Select(f => LeerTurno(Cola(f.FullName))).Where(t => t != null && t.Fin > desde).OrderBy(t => t.Fin).ToList();
    }

    // Solo el final: estos archivos pueden pesar muchos megas
    static string[] Cola(string ruta)
    {
        using (var f = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            f.Seek(-Math.Min(f.Length, 65536), SeekOrigin.End);
            using (var r = new StreamReader(f)) return r.ReadToEnd().Split('\n');
        }
    }

    // Se busca desde el final. Lo que haya dentro de los mensajes no cuenta: tiene que ser una línea de fin de turno
    static Turno LeerTurno(string[] lineas)
    {
        Turno t = null;
        string titulo = "";
        foreach (var linea in lineas.Reverse())
        {
            bool fin = t == null && linea.Contains("\"turn_duration\""), nombre = titulo == "" && linea.Contains("\"ai-title\"");
            JsonObject o;
            if (!(fin || nombre) || !JsonObject.TryParse(linea, out o)) continue;
            string tipo = o.GetNamedString("type", "");
            double ms;
            if (nombre && tipo == "ai-title") titulo = o.GetNamedString("aiTitle", "");
            else if (fin && tipo == "system" && o.GetNamedString("subtype", "") == "turn_duration" && Numero(o, "durationMs", out ms))
                t = new Turno { Fin = DateTime.Parse(o.GetNamedString("timestamp"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal), Dura = TimeSpan.FromMilliseconds(ms) };
        }
        if (t != null) t.Titulo = titulo;
        return t;
    }

    static bool PruebaClaude()
    {
        const string fin = "{\"type\":\"system\",\"subtype\":\"turn_duration\",\"durationMs\":90000,\"timestamp\":\"2026-12-22T08:00:00.000Z\"}";
        var t = LeerTurno(new[] { "resto cortado\"turn_duration\"", "{\"type\":\"ai-title\",\"aiTitle\":\"Mi tarea\"}", fin, "{\"type\":\"user\",\"message\":\"habla de \\\"turn_duration\\\"\"}", "" });
        return QuePide("{\"cwd\":\"C:\\\\x\\\\notch\"}") == "Espera tu permiso en notch" && QuePide("{}") == Idioma.Tr("Espera tu permiso") && QuePide("") == Idioma.Tr("Espera tu respuesta")
            && t != null && t.Titulo == "Mi tarea" && t.Dura == TimeSpan.FromSeconds(90) && t.Fin == new DateTime(2026, 12, 22, 8, 0, 0)
            && LeerTurno(new[] { "{\"type\":\"user\",\"x\":\"turn_duration\"}", "" }) == null;
    }

    static bool PruebaExtras()
    {
        var dias = new Dictionary<string, int> { { "2026-12-13", 10 }, { "2026-12-14", 25 }, { "2026-12-17", 50 } };
        return Salud("<DesignCapacity>57000</DesignCapacity><FullChargeCapacity>33940</FullChargeCapacity><CycleCount>425</CycleCount>") == "Salud 60 %, 425 ciclos" && Salud("") == ""
            && Lluvia(new[] { 0, 0, 0.3, 0 }) == 30 && Lluvia(new[] { 0.2, 0.5 }) == 0 && Lluvia(new[] { 0, 0.0 }) == 0 && Lluvia(new double[0]) == 0 && PruebaClaude() && PruebaMesa() && PruebaGitHub() && PruebaProximas() && PruebaVerso() && Velocidad(2048) == "2 KB/s" && Velocidad(-5) == "0 KB/s" && Velocidad(1572864) == "1,5 MB/s"
            && Estudiado(dias, new DateTime(2026, 12, 14), new DateTime(2026, 12, 17)) == 75
            && Gastado(37.4, new DateTime(2026, 1, 2), new DateTime(2026, 1, 1)) == 37 && Gastado(90, new DateTime(2026, 1, 1), new DateTime(2026, 1, 2)) == 0 && Gastado(120, null, new DateTime(2026, 1, 1)) == 100
            && CambioLimite(89, 90) == "mucho" && CambioLimite(91, 95) == "" && CambioLimite(92, 0) == "renovado" && CambioLimite(40, 0) == "" && CambioLimite(95, 95) == ""
            && EsNueva("v0.10.0", new Version("0.9.0.0")) && !EsNueva("v0.9.0", new Version("0.9.0.0")) && !EsNueva("beta", new Version("0.9.0.0"))
            && EsProvisional("C:\\x\\a.CRDOWNLOAD") && !EsProvisional("C:\\x\\a.pdf")
            && SeAbre("a.PDF") && !SeAbre("a.pdf.exe") && !SeAbre("a.lnk")
            && Cielo(0) == Idioma.Tr("Despejado") && Cielo(3) == Idioma.Tr("Nublado") && Cielo(61) == Idioma.Tr("Lluvia") && Cielo(95) == Idioma.Tr("Tormenta") && new[] { 0, 2, 3, 45, 61, 75, 80, 86, 95 }.All(c => Aero.Tiempo(Dibujo(c)) != null && Aero.Tiempo(Dibujo(c, true)) != null);
    }

    [DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(Microsoft.Win32.SafeHandles.SafeRegistryHandle clave, bool todo, int que, IntPtr aviso, bool aparte);
    [DllImport("user32.dll")] static extern short GetKeyState(int tecla);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, int con, int tecla);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint estado);
}
