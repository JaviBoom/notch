using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

// Estilo Frutiger Aero: iconos con detalle y un brillo suave sobre el negro. Todo son degradados fijos, así que no gasta más que el normal
static class Aero
{
    public static readonly bool Puesto = (int)(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Notch", "Aero", 0) ?? 0) == 1;

    static readonly ResourceDictionary pinceles = Leer(); // Aero.xaml: pinceles e iconos

    static ResourceDictionary Leer()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Aero.xaml")) return (ResourceDictionary)XamlReader.Load(s);
    }

    public static Brush Pincel(string cual, Color normal) { return Puesto ? (Brush)pinceles[cual] : new SolidColorBrush(normal); }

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

    // Los del estilo normal, con el mismo trazo que la lupa y el botón de Inicio. La clave es la letra de Segoe a la que sustituyen
    const string Altavoz = "M2.2,7.8 H4.9 L8.9,4.4 V15.6 L4.9,12.2 H2.2 Z ", Onda1 = "M11.9,8.2 A2.8,2.8 0 0 1 11.9,11.8 ", Onda2 = "M14.2,6 A6,6 0 0 1 14.2,14 ", Onda3 = "M16.5,3.9 A9,9 0 0 1 16.5,16.1";
    static readonly Dictionary<string, Geometry> trazos = new Dictionary<string, string>
    {
        { "\uE701", "M2,8 A11.3,11.3 0 0 1 18,8 M5.2,11.5 A6.8,6.8 0 0 1 14.8,11.5 M10,15.6 V15.7" }, // wifi
        { "\uE702", "M6,6.3 L14,13.7 L10,17.5 V2.5 L14,6.3 L6,13.7" }, // bluetooth
        { "\uE839", "M3,4 H17 V13.5 H13.6 V16.5 H6.4 V13.5 H3 Z M7,4.5 V8 M10,4.5 V8 M13,4.5 V8" }, // cable
        { "\uEB5E", "M2,8 A11.3,11.3 0 0 1 18,8 M5.2,11.5 A6.8,6.8 0 0 1 9.5,9.4 M12.6,12 L17.2,16.6 M17.2,12 L12.6,16.6" }, // sin red
        { "\uE74F", Altavoz + "M12.6,7.8 L17,12.2 M17,7.8 L12.6,12.2" }, { "\uE992", Altavoz }, { "\uE993", Altavoz + Onda1 }, { "\uE994", Altavoz + Onda1 + Onda2 }, { "\uE995", Altavoz + Onda1 + Onda2 + Onda3 },
        { "\uF0E3", "M6.8,4 H5.5 A2,2 0 0 0 3.5,6 V15.5 A2,2 0 0 0 5.5,17.5 H14.5 A2,2 0 0 0 16.5,15.5 V6 A2,2 0 0 0 14.5,4 H13.2 M7.5,2.5 H12.5 V5.5 H7.5 Z M7,10 H13 M7,13.5 H10.8" }, // portapapeles
        { "\uE7ED", Campana }, { "\uEA8F", Campana }
    }.ToDictionary(t => t.Key, t => Geometry.Parse(t.Value));
    const string Campana = "M10,2.6 A4.9,4.9 0 0 1 14.9,7.5 V10.8 L16.6,13.7 H3.4 L5.1,10.8 V7.5 A4.9,4.9 0 0 1 10,2.6 Z M8.2,16.9 A2.2,2.2 0 0 0 11.8,16.9";

    // Pone el dibujo encima de la letra de icono y lo cambia cuando ella cambia. Con orbe, las que no tienen dibujo van dentro de una bola de cristal
    public static void Ilustrar(TextBlock letra, double lado, bool orbe)
    {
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
        if (!Puesto) { Trazar(letra, hueco); return; }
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
        AlCambiar(letra, poner);
    }

    // Del color de la letra, que cambia con la barra clara u oscura. Las que no tienen dibujo se quedan como están
    static void Trazar(TextBlock letra, Grid hueco)
    {
        var trazo = Iconos.Trazo("");
        trazo.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = letra });
        var caja = new Viewbox { Width = 17, Height = 17, Child = trazo };
        hueco.Children.Add(caja);
        hueco.Children.Add(letra);
        AlCambiar(letra, (o, e) =>
        {
            Geometry hay;
            trazos.TryGetValue(letra.Text, out hay);
            hueco.Visibility = letra.Visibility;
            trazo.Data = hay;
            caja.Visibility = hay == null ? Visibility.Collapsed : Visibility.Visible;
            letra.Opacity = hay == null ? 1 : 0;
        });
    }

    static void AlCambiar(TextBlock letra, EventHandler poner)
    {
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)).AddValueChanged(letra, poner);
        DependencyPropertyDescriptor.FromProperty(UIElement.VisibilityProperty, typeof(TextBlock)).AddValueChanged(letra, poner);
        poner(null, null);
    }
}
