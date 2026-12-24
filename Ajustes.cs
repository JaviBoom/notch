using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

// La ventana de ajustes. Se abre con el clic derecho, la primera vez y al volver a abrir Notch.exe con él ya puesto
partial class Notch
{
    Window ajustes; // null si está cerrada

    T Aj<T>(string nombre) { return (T)ajustes.FindName(nombre); }

    static bool Puesto(string clave) { return (int)(Registry.GetValue(ClaveNotch, clave, 0) ?? 0) == 1; }

    void AbrirAjustes()
    {
        Registry.SetValue(ClaveNotch, "AjustesVistos", 1);
        if (ajustes != null) { ajustes.WindowState = WindowState.Normal; ajustes.Activate(); return; }
        using (var s = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Ajustes.xaml")))
            ajustes = (Window)XamlReader.Parse(Idioma.Traducir(s.ReadToEnd()));
        ajustes.Title = Idioma.Tr("Ajustes de Notch");
        ajustes.MaxHeight = SystemParameters.WorkArea.Height;
        ajustes.Closed += (o, e) => ajustes = null;
        foreach (var d in new[] { "logo", "general", "barra", "tiempo", "calendario" })
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(d + ".png")) Aj<Image>("D_" + d).Source = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Aj<TextBlock>("Version").Text = Idioma.Tr("Versión ") + Mia.ToString(3);

        Opcion("Inicio", Registry.GetValue(ClaveInicio, "Notch", null) != null, si =>
        {
            if (si) Registry.SetValue(ClaveInicio, "Notch", "\"" + Exe + "\"");
            else using (var k = Registry.CurrentUser.OpenSubKey(ClaveInicio.Substring(18), true)) k.DeleteValue("Notch", false);
        });
        foreach (var a in new[] { new { Cual = "AccesoInicio", Donde = Environment.SpecialFolder.Programs }, new { Cual = "AccesoEscritorio", Donde = Environment.SpecialFolder.DesktopDirectory } })
        {
            string cual = a.Cual, ruta = Path.Combine(Environment.GetFolderPath(a.Donde), "Notch.lnk");
            Opcion(cual, File.Exists(ruta), si =>
            {
                try { if (si) CrearAcceso(ruta); else File.Delete(ruta); }
                catch (Exception e) { Aj<CheckBox>(cual).IsChecked = !si; Contar((e.InnerException ?? e).Message); } // Windows no deja crearlo o borrarlo
            });
        }
        Opcion("Versiones", conVersiones, si => { Guardar("Versiones", conVersiones = si); proximaVersion = DateTime.MinValue; versionNueva = ""; });
        string idioma = Registry.GetValue(ClaveNotch, "Idioma", null) as string ?? "";
        foreach (var i in new[] { new { Cual = "IdiomaWindows", Valor = "" }, new { Cual = "IdiomaEs", Valor = "es" }, new { Cual = "IdiomaEn", Valor = "en" } })
        {
            string valor = i.Valor;
            var b = Aj<RadioButton>(i.Cual);
            b.IsChecked = idioma == valor;
            b.Checked += (o, e) => { Registry.SetValue(ClaveNotch, "Idioma", valor); Reiniciar(true); };
        }

        Opcion("Iconos", iconosPropios, si => Guardar("Iconos", iconosPropios = si));
        Opcion("Central", espejo.CierraCentral, si => Guardar("CierraCentral", espejo.CierraCentral = si));
        Opcion("Mesa", conMesa, si => { Guardar("Mesa", conMesa = si); EscucharPapeles(); });
        Opcion("LetraBarra", letraBarra, si => Guardar("LetraBarra", letraBarra = si));
        Opcion("Atajo", Puesto("AtajoMicro"), si =>
        {
            bool bien = PonerAtajo(si);
            if (si && !bien) { Aj<CheckBox>("Atajo").IsChecked = false; Contar(Idioma.Tr("Ctrl+Alt+M ya es de otro programa")); }
            Guardar("AtajoMicro", si && bien);
        });
        Opcion("Aero", Aero.Puesto, si => { Guardar("Aero", si); Reiniciar(true); });
        Opcion("GitHub", conGitHub, si => { Guardar("GitHub", conGitHub = si); subidas = null; proximoGitHub = DateTime.MinValue; });

        var ciudad = Aj<TextBox>("Ciudad");
        ciudad.Text = Ciudad;
        AlGuardar(ciudad, Aj<Button>("GuardarCiudad"), async () =>
        {
            string nombre = ciudad.Text;
            bool bien = await Task.Run(() => PonerCiudad(nombre));
            proximoTiempo = DateTime.MinValue;
            if (ajustes == null) return;
            if (bien) ciudad.Text = Ciudad;
            Contar(!bien ? Idioma.Tr("No se encuentra esa ciudad. Mira el nombre o la conexión") : Ciudad == "" ? Idioma.Tr("Quitado") : Idioma.Tr("Guardado. Sale en el panel de la hora"));
        });

        var agenda = Aj<TextBox>("Agenda");
        Aj<Button>("QuitarAgenda").IsEnabled = EnlaceAgenda() != "";
        AlGuardar(agenda, Aj<Button>("GuardarAgenda"), () =>
        {
            string enlace = agenda.Text.Trim();
            if (!EsAgenda(enlace)) { Contar(Idioma.Tr("Eso no es una dirección iCal: empieza por https y acaba en .ics")); return; }
            agenda.Text = ""; // es secreta: que no se quede a la vista
            PonerAgenda(enlace);
        });
        Aj<Button>("QuitarAgenda").Click += (o, e) => { PonerAgenda(""); Contar(Idioma.Tr("Quitado")); };

        Aj<Button>("Ayuda").Click += (o, e) => Process.Start("https://github.com/JaviBoom/notch/blob/main/README" + (Idioma.Ingles ? ".en" : "") + ".md");
        Aj<Button>("Cerrar").Click += (o, e) => Application.Current.Shutdown();

        int si1 = 1;
        DwmSetWindowAttribute(new WindowInteropHelper(ajustes).EnsureHandle(), 20, ref si1, 4); // el marco oscuro, como lo de dentro
        ajustes.Show();
        ajustes.Activate();
    }

    void Opcion(string cual, bool puesta, Action<bool> alCambiar)
    {
        var c = Aj<CheckBox>(cual);
        c.IsChecked = puesta;
        RoutedEventHandler cambia = (o, e) => { Contar(""); alCambiar(c.IsChecked == true); };
        c.Checked += cambia; // y no Click: con un lector de pantalla no llega
        c.Unchecked += cambia;
    }

    static void Guardar(string clave, bool si) { Registry.SetValue(ClaveNotch, clave, si ? 1 : 0); }

    static void AlGuardar(TextBox caja, Button boton, Action guardar)
    {
        boton.Click += (o, e) => guardar();
        caja.KeyDown += (o, e) => { if (e.Key == Key.Enter) guardar(); };
    }

    void Contar(string que) { if (ajustes != null) Aj<TextBlock>("Estado").Text = que; }

    static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

    static void CrearAcceso(string ruta)
    {
        var tipo = Type.GetTypeFromProgID("WScript.Shell");
        object acceso = tipo.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, Activator.CreateInstance(tipo), new object[] { ruta });
        acceso.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, acceso, new object[] { Exe });
        acceso.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, acceso, null);
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int cual, ref int valor, int tamano);
}
