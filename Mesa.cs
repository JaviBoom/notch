using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Media.Ocr;

// La mesa: lo último copiado, archivos dejados a mano, notas y recordatorios, y copiar el texto de la pantalla
partial class Notch
{
    class Copiado { public string Texto; public byte[] Imagen; public ImageSource Mini; }
    class Nota { public DateTime Cuando; public string Texto; } // sin hora, DateTime.MinValue

    static readonly string CarpetaMesa = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Notch");
    const int MaxCopiados = 12, MaxImagenes = 4;
    readonly List<Copiado> copiados = new List<Copiado>(); // solo en memoria: aquí puede haber cualquier cosa
    readonly List<string> dejados = new List<string>(); // rutas, no copias
    readonly List<Nota> notas = new List<Nota>();
    bool conMesa = (int)(Registry.GetValue(ClaveNotch, "Mesa", 1) ?? 1) == 1;
    DateTime leerTextoHasta; // se ha pedido recortar para sacar el texto
    int avisoPapeles;

    void PrepararMesa()
    {
        dejados.AddRange(LeerLineas("archivos.txt").Where(r => File.Exists(r) || Directory.Exists(r)));
        notas.AddRange(LeerLineas("notas.txt").Select(DeLinea).Where(n => n != null));

        var opcion = El<MenuItem>("Mesa");
        opcion.IsChecked = conMesa;
        opcion.Click += (o, e) => { conMesa = opcion.IsChecked; Registry.SetValue(ClaveNotch, "Mesa", conMesa ? 1 : 0); EscucharPapeles(); };
        EscucharPapeles();
        HwndSource.FromHwnd(ventana).AddHook(MensajePapeles);

        var zona = zonas[Vista.Mesa];
        foreach (var donde in new[] { zona, paneles[Vista.Mesa] })
        {
            donde.AllowDrop = true;
            // Arrastrando, el ratón es de Windows y no cuenta como "encima": hay que abrirlo y mantenerlo abierto desde aquí
            donde.DragOver += (o, e) =>
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link | (e.AllowedEffects & DragDropEffects.Copy) : DragDropEffects.None;
                if (e.Effects != DragDropEffects.None) { abiertoHasta = DateTime.Now.AddSeconds(1); Poner(Vista.Mesa); }
                e.Handled = true;
            };
            donde.Drop += (o, e) =>
            {
                var rutas = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (rutas == null) return;
                e.Effects = DragDropEffects.Link; // el original se queda donde está
                e.Handled = true;
                foreach (var r in rutas) { dejados.Remove(r); dejados.Insert(0, r); }
                if (dejados.Count > 20) dejados.RemoveRange(20, dejados.Count - 20);
                GuardarLineas("archivos.txt", dejados);
                PintarMesa();
            };
        }

        El<Button>("VaciarPapeles").Click += (o, e) => { copiados.Clear(); PintarMesa(); };
        El<Button>("VaciarArchivos").Click += (o, e) => { dejados.Clear(); GuardarLineas("archivos.txt", dejados); PintarMesa(); };
        El<Button>("ColorPantalla").Click += (o, e) => { Poner(Vista.Nada); ElegirColor(); };
        El<Button>("TextoPantalla").Click += (o, e) => { leerTextoHasta = DateTime.Now.AddMinutes(1); Poner(Vista.Nada); AbrirWindows("ms-screenclip:"); };

        // Nuestras ventanas no cogen el teclado: solo mientras se escribe, y luego se devuelve a la que lo tenía
        var caja = El<TextBox>("Apuntar");
        IntPtr antes = IntPtr.Zero;
        Action soltar = () => { Keyboard.ClearFocus(); if (antes != IntPtr.Zero) Win32.SetForegroundWindow(antes); antes = IntPtr.Zero; };
        caja.PreviewMouseLeftButtonDown += (o, e) =>
        {
            if (caja.IsKeyboardFocused) return;
            antes = Win32.GetForegroundWindow();
            Win32.SetForegroundWindow(ventanaPaneles);
            winPaneles.Activate();
            Keyboard.Focus(caja);
            e.Handled = true;
        };
        caja.TextChanged += (o, e) => Ver("ApuntarAyuda", caja.Text == "");
        caja.PreviewKeyDown += (o, e) =>
        {
            if (e.Key == Key.Escape) { caja.Text = ""; soltar(); }
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (caja.Text.Trim() == "") { soltar(); return; }
            var nueva = Apuntada(caja.Text.Trim(), DateTime.Now);
            notas.Insert(0, nueva);
            caja.Text = "";
            GuardarNotas();
            PintarMesa();
            soltar();
        };
    }

    bool Escribiendo { get { return vista == Vista.Mesa && winPaneles.IsActive && El<TextBox>("Apuntar").IsKeyboardFocused; } }

    // ---- Portapapeles

    void EscucharPapeles()
    {
        RemoveClipboardFormatListener(ventana);
        if (conMesa) AddClipboardFormatListener(ventana); else copiados.Clear();
    }

    IntPtr MensajePapeles(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool hecho)
    {
        if (msg == 0x031D) // ha cambiado el portapapeles
        {
            int este = ++avisoPapeles; // un programa puede avisar varias veces por una sola copia
            EnSta(() =>
            {
                Thread.Sleep(120);
                if (este != avisoPapeles) return;
                var c = LeerPapeles();
                if (c != null) win.Dispatcher.BeginInvoke(new Action(() => Llega(c)));
            });
        }
        return IntPtr.Zero;
    }

    // Una ventana que casi no se ve encima de todo, para que el clic no le llegue a lo que hay debajo
    static void ElegirColor()
    {
        var capa = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), Topmost = true, ShowInTaskbar = false, Cursor = Cursors.Cross,
            Left = SystemParameters.VirtualScreenLeft, Top = SystemParameters.VirtualScreenTop, Width = SystemParameters.VirtualScreenWidth, Height = SystemParameters.VirtualScreenHeight
        };
        capa.KeyDown += (o, e) => { if (e.Key == Key.Escape) capa.Close(); };
        capa.MouseRightButtonUp += (o, e) => capa.Close();
        capa.MouseLeftButtonUp += (o, e) =>
        {
            Win32.Punto p;
            bool hay = Win32.GetCursorPos(out p);
            capa.Close();
            if (hay) EnSta(() =>
            {
                Thread.Sleep(80); // a que la capa se haya quitado de la pantalla
                var c = Win32.Pixel(p);
                if (c != null) Clipboard.SetText(Hex(c.Value)); // el aviso de «Copiado» sale solo
            });
        };
        capa.Show();
        capa.Activate();
    }

    static string Hex(Color c) { return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }

    // El portapapeles puede hacer esperar al programa que copió: nunca en el hilo que pinta
    static void EnSta(Action que)
    {
        var hilo = new Thread(() => { try { que(); } catch (Exception) { } }) { IsBackground = true }; // lo tiene cogido otro programa, o lo copiado está a medias
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
    }

    static Copiado LeerPapeles()
    {
        var d = Clipboard.GetDataObject();
        if (d == null || EsPrivado(d)) return null;
        var texto = d.GetDataPresent(DataFormats.UnicodeText) ? d.GetData(DataFormats.UnicodeText) as string : null;
        if (!string.IsNullOrWhiteSpace(texto)) return texto.Length > 200000 ? null : new Copiado { Texto = texto };
        if (!Clipboard.ContainsImage()) return null;
        var img = Clipboard.GetImage();
        if (img == null) return null;
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(img, PixelFormats.Bgr32, null, 0))); // los recortes de Windows llegan con la transparencia mal
        using (var m = new MemoryStream()) { png.Save(m); return new Copiado { Imagen = m.ToArray(), Mini = DePng(m.ToArray(), 72) }; }
    }

    // Los gestores de contraseñas marcan lo que no se debe guardar
    static bool EsPrivado(IDataObject d)
    {
        if (d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return true;
        if (!d.GetDataPresent("CanIncludeInClipboardHistory")) return false;
        var s = d.GetData("CanIncludeInClipboardHistory") as Stream;
        return s == null || s.ReadByte() <= 0; // un número: 0 es que no
    }

    static BitmapImage DePng(byte[] png, int alto)
    {
        using (var m = new MemoryStream(png))
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            if (alto > 0) img.DecodePixelHeight = alto;
            img.StreamSource = m;
            img.EndInit();
            img.Freeze(); // viene de otro hilo
            return img;
        }
    }

    void Llega(Copiado c)
    {
        if (!conMesa) return;
        if (c.Imagen != null && DateTime.Now < leerTextoHasta) { leerTextoHasta = DateTime.MinValue; SacarTexto(c.Imagen); return; }
        Guardar(copiados, c);
        if (vista == Vista.Mesa) PintarMesa();
    }

    // Lo repetido sube al principio. Las imágenes pesan: solo unas pocas
    static void Guardar(List<Copiado> lista, Copiado c)
    {
        lista.RemoveAll(x => c.Texto != null ? x.Texto == c.Texto : x.Imagen != null && x.Imagen.SequenceEqual(c.Imagen));
        lista.Insert(0, c);
        foreach (var sobra in lista.Where(x => x.Imagen != null).Skip(MaxImagenes).Concat(lista.Skip(MaxCopiados)).ToList()) lista.Remove(sobra);
    }

    void Copiar(Copiado c)
    {
        Poner(Vista.Nada);
        EnSta(() =>
        {
            if (c.Texto != null) Clipboard.SetDataObject(c.Texto, true); else Clipboard.SetDataObject(new DataObject(DataFormats.Bitmap, DePng(c.Imagen, 0)), true);
            win.Dispatcher.BeginInvoke(new Action(() => Avisar("copiado", "\uE8C8", Idioma.Tr("Copiado"), c.Texto == null ? Idioma.Tr("Imagen") : UnaLinea(c.Texto), -1, null, 1.8)));
        });
    }

    // ---- Texto de una imagen, con el lector que trae Windows. No sale del PC

    async void SacarTexto(byte[] png)
    {
        try
        {
            var lector = OcrEngine.TryCreateFromUserProfileLanguages();
            if (lector == null) { Avisar("texto", "\uE8D2", Idioma.Tr("No se puede leer"), Idioma.Tr("Windows no tiene el lector de texto"), -1, null, 4); return; }
            using (var flujo = new Windows.Storage.Streams.InMemoryRandomAccessStream())
            {
                using (var escribe = new Windows.Storage.Streams.DataWriter(flujo)) { escribe.WriteBytes(png); await escribe.StoreAsync().Esperar(); escribe.DetachStream(); }
                flujo.Seek(0);
                var imagen = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(flujo).Esperar();
                using (var mapa = await imagen.GetSoftwareBitmapAsync().Esperar())
                {
                    var leido = await lector.RecognizeAsync(mapa).Esperar();
                    string texto = string.Join("\r\n", leido.Lines.Select(x => x.Text));
                    if (texto == "") Avisar("texto", "\uE8D2", Idioma.Tr("No hay texto"), Idioma.Tr("En lo que has recortado"), -1, null, 3);
                    else Copiar(new Copiado { Texto = texto });
                }
            }
        }
        catch (Exception) { Avisar("texto", "\uE8D2", Idioma.Tr("No se puede leer"), "Prueba con un trozo más pequeño", -1, null, 4); } // demasiado grande o a medias
    }

    // ---- Notas y recordatorios

    // "en 20 min sacar la pizza", "en 1 h: llamar", "a las 18:30 entreno". Lo demás es una nota
    static Nota Apuntada(string texto, DateTime ahora)
    {
        var m = Regex.Match(texto, @"^(?:en|dentro de|in)\s+(\d{1,3})\s*(minutos?|minutes?|mins?|m|horas?|hours?|h)\b[\s,:.]*(.*)$", RegexOptions.IgnoreCase);
        if (m.Success)
        {
            int n = int.Parse(m.Groups[1].Value);
            return new Nota { Cuando = ahora.AddMinutes(m.Groups[2].Value.ToLower()[0] == 'h' ? n * 60 : n), Texto = m.Groups[3].Value == "" ? Idioma.Tr("Es la hora") : m.Groups[3].Value };
        }
        m = Regex.Match(texto, @"^(?:a las?|at)\s+(\d{1,2})(?:[:.](\d{2}))?\b[\s,:.]*(.*)$", RegexOptions.IgnoreCase);
        int h, min = 0;
        if (m.Success && (h = int.Parse(m.Groups[1].Value)) < 24 && (m.Groups[2].Value == "" || (min = int.Parse(m.Groups[2].Value)) < 60))
        {
            var cuando = ahora.Date.AddHours(h).AddMinutes(min);
            return new Nota { Cuando = cuando <= ahora ? cuando.AddDays(1) : cuando, Texto = m.Groups[3].Value == "" ? Idioma.Tr("Es la hora") : m.Groups[3].Value };
        }
        return new Nota { Texto = texto };
    }

    void MirarRecordatorios()
    {
        var toca = notas.Where(n => n.Cuando != DateTime.MinValue && n.Cuando <= DateTime.Now).OrderBy(n => n.Cuando).FirstOrDefault();
        if (toca == null || islaQue == "recordatorio") return; // de uno en uno
        if (!Avisar("recordatorio", "\uEA8F", toca.Texto, Idioma.Tr("Recordatorio de las ") + toca.Cuando.ToString("H:mm", Es), -1, null, 12, () => { })) return; // no hay sitio: se prueba otra vez en un segundo
        System.Media.SystemSounds.Asterisk.Play();
        notas.Remove(toca);
        GuardarNotas();
        if (vista == Vista.Mesa) PintarMesa();
    }

    static string ALinea(Nota n) { return n.Cuando.Ticks + "\t" + UnaLinea(n.Texto); }

    static Nota DeLinea(string s)
    {
        int t = s.IndexOf('\t');
        long cuando;
        return t > 0 && long.TryParse(s.Substring(0, t), out cuando) && cuando >= 0 && cuando <= DateTime.MaxValue.Ticks ? new Nota { Cuando = new DateTime(cuando), Texto = s.Substring(t + 1) } : null;
    }

    void GuardarNotas() { GuardarLineas("notas.txt", notas.Select(ALinea)); }

    static string[] LeerLineas(string archivo)
    {
        try { return File.ReadAllLines(Path.Combine(CarpetaMesa, archivo)); }
        catch (Exception) { return new string[0]; } // todavía no hay nada guardado
    }

    void GuardarLineas(string archivo, IEnumerable<string> lineas)
    {
        try { Directory.CreateDirectory(CarpetaMesa); File.WriteAllLines(Path.Combine(CarpetaMesa, archivo), lineas); }
        catch (Exception e) { Avisar("mesa", "\uE7BA", Idioma.Tr("No se ha podido guardar"), e.Message, -1, null, 5); }
    }

    static string UnaLinea(string s)
    {
        s = s.Length > 300 ? s.Substring(0, 300) : s;
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    // ---- El panel

    void PintarMesa()
    {
        var lista = El<StackPanel>("Papeles");
        lista.Children.Clear();
        foreach (var x in copiados)
        {
            var c = x;
            FrameworkElement dibujo;
            if (c.Texto != null) dibujo = Renglon(UnaLinea(c.Texto));
            else
            {
                var con = new DockPanel();
                var texto = new Button { Style = (Style)win.FindResource("Texto"), Content = Idioma.Tr("Copiar su texto"), FontSize = 11, Foreground = Gris, VerticalAlignment = VerticalAlignment.Center };
                texto.Click += (o, e) => { Poner(Vista.Nada); SacarTexto(c.Imagen); };
                DockPanel.SetDock(texto, Dock.Right);
                con.Children.Add(texto);
                con.Children.Add(new Border { Height = 36, HorizontalAlignment = HorizontalAlignment.Left, Child = Imagen(c.Mini) });
                dibujo = con;
            }
            lista.Children.Add(FilaMesa(dibujo, () => Copiar(c), () => copiados.Remove(c)));
        }
        Ver("SinPapeles", copiados.Count == 0);
        El<Button>("VaciarPapeles").Visibility = copiados.Count > 0 ? Visibility.Visible : Visibility.Hidden;

        lista = El<StackPanel>("Archivos");
        lista.Children.Clear();
        foreach (var x in dejados)
        {
            string ruta = x;
            var fila = FilaMesa(Renglon(Path.GetFileName(ruta.TrimEnd('\\'))), () => AbrirDejado(ruta), () => { dejados.Remove(ruta); GuardarLineas("archivos.txt", dejados); });
            fila.ToolTip = ruta;
            var desde = new Point();
            // Se retiene el ratón: si sale deprisa de la fila, tiene que enterarse igual. En la X no llega aquí
            fila.MouseLeftButtonDown += (o, e) => { desde = e.GetPosition(fila); fila.CaptureMouse(); };
            fila.PreviewMouseLeftButtonUp += (o, e) => { if (fila.IsMouseCaptured) fila.ReleaseMouseCapture(); };
            fila.PreviewMouseMove += (o, e) =>
            {
                var d = e.GetPosition(fila) - desde;
                if (!fila.IsMouseCaptured || Math.Abs(d.X) + Math.Abs(d.Y) < 8) return;
                fila.ReleaseMouseCapture();
                if (File.Exists(ruta) || Directory.Exists(ruta)) DragDrop.DoDragDrop(fila, new DataObject(DataFormats.FileDrop, new[] { ruta }), DragDropEffects.Copy | DragDropEffects.Link); // sin mover: aquí no se pierde nada
            };
            lista.Children.Add(fila);
        }
        Ver("SinArchivos", dejados.Count == 0);
        El<Button>("VaciarArchivos").Visibility = dejados.Count > 0 ? Visibility.Visible : Visibility.Hidden;

        lista = El<StackPanel>("Notas");
        lista.Children.Clear();
        foreach (var x in notas.OrderBy(n => n.Cuando == DateTime.MinValue).ThenBy(n => n.Cuando))
        {
            var n = x;
            string hora = n.Cuando == DateTime.MinValue ? "" : (n.Cuando.Date == DateTime.Today ? "" : n.Cuando.ToString("ddd ", Es)) + n.Cuando.ToString("H:mm", Es) + "  ";
            var fila = FilaMesa(Renglon(hora + n.Texto), () => Copiar(new Copiado { Texto = n.Texto }), () => { notas.Remove(n); GuardarNotas(); });
            fila.ToolTip = n.Texto;
            lista.Children.Add(fila);
        }
    }

    static TextBlock Renglon(string s) { return new TextBlock { Text = s, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }; }

    Border FilaMesa(FrameworkElement dibujo, Action pulsar, Action quitar)
    {
        var dentro = new DockPanel();
        var equis = new Button { Content = "\uE711", FontSize = 9, Width = 20, Height = 20 };
        System.Windows.Automation.AutomationProperties.SetName(equis, Idioma.Tr("Quitar"));
        equis.Click += (o, e) => { quitar(); PintarMesa(); };
        DockPanel.SetDock(equis, Dock.Right);
        dentro.Children.Add(equis);
        dentro.Children.Add(dibujo);
        var fila = new Border { Style = (Style)win.FindResource("Zona"), Margin = new Thickness(0), Padding = new Thickness(8, 3, 4, 3), Child = dentro };
        fila.MouseLeftButtonUp += (o, e) => pulsar();
        return fila;
    }

    void AbrirDejado(string ruta)
    {
        Poner(Vista.Nada);
        if (!File.Exists(ruta) && !Directory.Exists(ruta)) { Avisar("mesa", "\uE7BA", Idioma.Tr("Ya no está ahí"), Path.GetFileName(ruta), -1, null, 4); return; }
        // Los programas se enseñan en su carpeta, como con las descargas
        if (Directory.Exists(ruta) || SeAbre(ruta)) Process.Start("explorer.exe", "\"" + ruta + "\""); else Process.Start("explorer.exe", "/select,\"" + ruta + "\"");
    }

    static bool PruebaMesa()
    {
        var a = new DateTime(2026, 12, 22, 17, 0, 0);
        var p = Apuntada("en 20 min, sacar la pizza", a);
        if (Hex(Color.FromRgb(10, 132, 255)) != "#0A84FF") return false;
        var lista = new List<Copiado>();
        foreach (var t in new[] { "a", "b", "a" }) Guardar(lista, new Copiado { Texto = t });
        for (byte i = 0; i < 6; i++) Guardar(lista, new Copiado { Imagen = new[] { i } });
        return p.Cuando == a.AddMinutes(20) && p.Texto == "sacar la pizza"
            && Apuntada("En 2 horas llamar", a).Cuando == a.AddHours(2) && Apuntada("in 2 hours call", a).Cuando == a.AddHours(2) && Apuntada("in 2 hours call", a).Texto == "call" && Apuntada("at 18:30 gym", a).Cuando == a.AddMinutes(90) && Apuntada("a las 18:30 entreno", a).Cuando == a.AddMinutes(90) && Apuntada("a las 9 clase", a).Cuando == new DateTime(2026, 12, 23, 9, 0, 0)
            && Apuntada("en 3 meses acabo", a).Cuando == DateTime.MinValue && Apuntada("a las 45 cosas", a).Cuando == DateTime.MinValue && Apuntada("comprar pan", a).Texto == "comprar pan"
            && DeLinea(ALinea(p)).Cuando == p.Cuando && DeLinea(ALinea(p)).Texto == p.Texto && DeLinea("roto") == null
            && lista.Count(c => c.Imagen != null) == MaxImagenes && lista.Count(c => c.Texto != null) == 2 && lista.First(c => c.Texto != null).Texto == "a";
    }

    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
}
