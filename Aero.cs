using System;
using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

// Estilo Frutiger Aero: cristal azul y verde agua con brillo. Todo son degradados fijos, así que no gasta más que el normal
static class Aero
{
    public static readonly bool Puesto = (int)(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Notch", "Aero", 0) ?? 0) == 1;

    static readonly ResourceDictionary pinceles = Leer(); // Aero.xaml: pinceles e iconos

    static ResourceDictionary Leer()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Aero.xaml")) return (ResourceDictionary)XamlReader.Load(s);
    }

    public static Brush Pincel(string cual, Color normal) { return Puesto ? (Brush)pinceles[cual] : new SolidColorBrush(normal); }

    // Los grises y el rojo del estilo normal no se leen sobre el cristal
    public static string Ajustar(string xaml) { return !Puesto ? xaml : xaml.Replace("#A6A6A6", "#CFE3EC").Replace("#8A8A8A", "#B4D0DC").Replace("#6E6E73", "#9DBCCB").Replace("#3A3A3A", "#38FFFFFF").Replace("Foreground=\"#FF453A\"", "Foreground=\"#FF9A8C\""); }

    public static void Vestir(ResourceDictionary recursos)
    {
        if (Puesto) foreach (var clave in pinceles.Keys) if (recursos.Contains(clave)) recursos[clave] = pinceles[clave];
    }

    public static ImageSource Tiempo(string cual) { return (ImageSource)pinceles[cual]; }

    // null si no está puesto o no hay dibujo para eso
    public static ImageSource Dibujo(string cual)
    {
        cual = cual == "\uEA8F" ? "\uE7ED" : cual == "\uE706" ? "sol" : cual == "\uE753" ? "lluvia" : cual; // comparten dibujo
        return Puesto && pinceles.Contains(cual) ? pinceles[cual] as ImageSource : null;
    }

    // Pone el dibujo encima de la letra de icono y lo cambia cuando ella cambia. Con orbe, las que no tienen dibujo van dentro de una bola de cristal
    public static void Ilustrar(TextBlock letra, double lado, bool orbe)
    {
        if (!Puesto) return;
        var hueco = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = letra.Margin };
        letra.Margin = new Thickness(0);
        var borde = letra.Parent as Border;
        if (borde != null) { borde.Child = null; borde.Child = hueco; }
        else
        {
            var padre = (Panel)letra.Parent;
            int sitio = padre.Children.IndexOf(letra);
            padre.Children.RemoveAt(sitio);
            padre.Children.Insert(sitio, hueco);
            DockPanel.SetDock(hueco, DockPanel.GetDock(letra));
        }
        var bola = new Ellipse { Width = lado, Height = lado };
        var dibujo = new Image { Width = lado, Height = lado };
        foreach (var x in new UIElement[] { bola, dibujo, letra }) hueco.Children.Add(x);
        letra.HorizontalAlignment = HorizontalAlignment.Center;
        letra.VerticalAlignment = VerticalAlignment.Center;
        if (orbe) letra.FontSize = lado * 0.5;
        EventHandler poner = (o, e) =>
        {
            var hay = Dibujo(letra.Text);
            hueco.Visibility = letra.Visibility;
            dibujo.Source = hay;
            letra.Opacity = hay == null ? 1 : 0;
            bola.Fill = hay != null || !orbe ? null : (Brush)pinceles[letra.Text == "\uE73E" ? "OrbeVerde" : letra.Text == "\uEA39" ? "OrbeRojo" : "Orbe"];
        };
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(letra, poner);
        DependencyPropertyDescriptor.FromProperty(UIElement.VisibilityProperty, typeof(TextBlock)).AddValueChanged(letra, poner);
        poner(null, null);
    }
}
