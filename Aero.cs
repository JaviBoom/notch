using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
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
        { "\uE7ED", Campana }, { "\uEA8F", Campana },
        // Las que empiezan por F1 van rellenas
        { "\uE768", "F1 M6.5,4 L15.5,10 L6.5,16 Z" }, { "\uE769", "F1 M6.2,4.5 H7 V15.5 H6.2 Z M13,4.5 H13.8 V15.5 H13 Z" }, // reproducir y pausa
        { "\uE892", "F1 M15.5,4.5 L7.5,10 L15.5,15.5 Z M4.2,4.5 V15.5" }, { "\uE893", "F1 M4.5,4.5 L12.5,10 L4.5,15.5 Z M15.8,4.5 V15.5" }, // anterior y siguiente
        { "\uED3C", "M8,2.8 L4.6,5.8 L8,8.8 M4.8,5.8 H11 A5.6,5.6 0 1 1 5.4,11.4" }, { "\uED3D", "M12,2.8 L15.4,5.8 L12,8.8 M15.2,5.8 H9 A5.6,5.6 0 1 0 14.6,11.4" }, // atrás y adelante
        { "\uE8B1", "M2.5,5.5 H5 C10,5.5 9,14.5 14.5,14.5 H17 M2.5,14.5 H5 C6.8,14.5 7.8,13.3 8.5,11.9 M11.2,7.9 C11.9,6.5 12.9,5.5 14.5,5.5 H17 M14.8,3 L17.4,5.5 L14.8,8 M14.8,12 L17.4,14.5 L14.8,17" }, // aleatorio
        { "\uE8EE", Repetir }, { "\uE8ED", Repetir + " M9,9 L10.4,8 V12.2" },
        { "\uE8AB", "M3.5,7 H16.5 M13.2,3.6 L16.6,7 M3.4,13 H16.5 M3.4,13 L6.8,16.4" }, // otro reproductor
        { "\uE711", "M4.5,4.5 L15.5,15.5 M15.5,4.5 L4.5,15.5" }, { "\uE73E", "M3.5,10.5 L8,15 L16.5,5.5" }, { "\uEA39", Circulo + "M7.4,7.4 L12.6,12.6 M12.6,7.4 L7.4,12.6" },
        { "\uE76B", "M12.5,4 L6.5,10 L12.5,16" }, { "\uE76C", "M7.5,4 L13.5,10 L7.5,16" },
        { "\uE720", Micro }, { "\uEC54", Micro + " M3,3 L17,17" },
        { "\uE722", "M7,5.5 L8.2,3.5 H11.8 L13,5.5 H15.5 A2,2 0 0 1 17.5,7.5 V14 A2,2 0 0 1 15.5,16 H4.5 A2,2 0 0 1 2.5,14 V7.5 A2,2 0 0 1 4.5,5.5 Z M7.2,10.6 A2.8,2.8 0 1 1 12.8,10.6 A2.8,2.8 0 1 1 7.2,10.6 Z" }, // cámara
        { "\uE787", "M5,4 H15 A2,2 0 0 1 17,6 V15 A2,2 0 0 1 15,17 H5 A2,2 0 0 1 3,15 V6 A2,2 0 0 1 5,4 Z M3,8.3 H17 M6.8,2.3 V5 M13.2,2.3 V5" }, // calendario
        { "\uE7BA", "M10,3 L17.8,16.5 H2.2 Z M10,8 V11.6 M10,14 V14.1" }, // cuidado
        { "\uE7F6", "M3,13 V10 A7,7 0 0 1 17,10 V13 M3,11.5 H5.8 V16.5 H4.5 A1.5,1.5 0 0 1 3,15 Z M17,11.5 H14.2 V16.5 H15.5 A1.5,1.5 0 0 0 17,15 Z" }, // cascos
        { "\uE83F", "M4,6 H14 A2,2 0 0 1 16,8 V12 A2,2 0 0 1 14,14 H4 A2,2 0 0 1 2,12 V8 A2,2 0 0 1 4,6 Z M18.5,8.8 V11.2 M5.5,9 V11" }, { "\uE945", "F1 M11.5,2.5 L4.5,11.2 H9.2 L8.5,17.5 L15.5,8.8 H10.8 Z" }, // batería y rayo
        { "\uE88E", "M6,9 H14 V15 A2.5,2.5 0 0 1 11.5,17.5 H8.5 A2.5,2.5 0 0 1 6,15 Z M7.5,9 V3 H12.5 V9 M10,5.8 V5.9" }, // USB
        { "\uE896", "M10,3 V12.5 M6,8.8 L10,12.8 L14,8.8 M3.5,16.5 H16.5" }, // descarga
        { "\uE8C8", "M8.5,7 H15 A1.5,1.5 0 0 1 16.5,8.5 V15.5 A1.5,1.5 0 0 1 15,17 H8.5 A1.5,1.5 0 0 1 7,15.5 V8.5 A1.5,1.5 0 0 1 8.5,7 Z M4,12.5 A1.5,1.5 0 0 1 3.5,11.5 V4.5 A1.5,1.5 0 0 1 5,3 H11.5 A1.5,1.5 0 0 1 12.8,3.8" }, // copiar
        { "\uE8D2", "M4,16.5 L10,3.5 L16,16.5 M6.2,11.8 H13.8" }, // mayúsculas
        { "\uE8D6", "M7.8,14.8 A2.2,2.2 0 1 1 3.4,14.8 A2.2,2.2 0 1 1 7.8,14.8 Z M16.2,13 A2.2,2.2 0 1 1 11.8,13 A2.2,2.2 0 1 1 16.2,13 Z M7.8,14.8 V5 L16.2,3 V13" }, // canción
        { "\uE916", "M3.8,11.5 A6.2,6.2 0 1 1 16.2,11.5 A6.2,6.2 0 1 1 3.8,11.5 Z M10,8 V11.5 L12.2,13 M8,2.5 H12" }, // cronómetro
        { "\uE9CE", Circulo + "M7.8,8 A2.2,2.2 0 1 1 10,10.4 V11.2 M10,13.8 V13.9" }, // pregunta
        { "\uEDA2", "M4.5,4.5 H15.5 L17.5,11 V14.5 A1.5,1.5 0 0 1 16,16 H4 A1.5,1.5 0 0 1 2.5,14.5 V11 Z M2.5,11 H17.5 M13.8,13.5 V13.6" }, // disco
        { "\uE709", "M10,2.5 A1.4,1.4 0 0 1 11.4,4 V7.8 L17.5,11.6 V13.4 L11.4,11.6 V14.8 L13.2,16.3 V17.6 L10,16.8 L6.8,17.6 V16.3 L8.6,14.8 V11.6 L2.5,13.4 V11.6 L8.6,7.8 V4 A1.4,1.4 0 0 1 10,2.5 Z" }, // avión
        { "\uE706", "M6.8,10 A3.2,3.2 0 1 1 13.2,10 A3.2,3.2 0 1 1 6.8,10 Z M10,2 V3.6 M10,16.4 V18 M2,10 H3.6 M16.4,10 H18 M4.4,4.4 L5.5,5.5 M14.5,14.5 L15.6,15.6 M15.6,4.4 L14.5,5.5 M5.5,14.5 L4.4,15.6" }, // sol
        { "\uE753", "M5.5,12.5 A3.2,3.2 0 0 1 5.6,6.2 A4.6,4.6 0 0 1 14.4,6.4 A3.1,3.1 0 0 1 14.6,12.5 Z M7,15.2 L6.3,17 M10.4,15.2 L9.7,17 M13.8,15.2 L13.1,17" } // lluvia
    }.ToDictionary(t => t.Key, t => Geometry.Parse(t.Value));
    const string Campana = "M10,2.6 A4.9,4.9 0 0 1 14.9,7.5 V10.8 L16.6,13.7 H3.4 L5.1,10.8 V7.5 A4.9,4.9 0 0 1 10,2.6 Z M8.2,16.9 A2.2,2.2 0 0 0 11.8,16.9",
        Circulo = "M3,10 A7,7 0 1 1 17,10 A7,7 0 1 1 3,10 Z ", Micro = "M10,2.5 A2.6,2.6 0 0 1 12.6,5.1 V9.4 A2.6,2.6 0 0 1 7.4,9.4 V5.1 A2.6,2.6 0 0 1 10,2.5 Z M4.5,9.5 A5.5,5.5 0 0 0 15.5,9.5 M10,15 V17.5",
        Repetir = "M3.5,9.5 V8.5 A3,3 0 0 1 6.5,5.5 H16 M13.4,2.8 L16.2,5.5 L13.4,8.2 M16.5,10.5 V11.5 A3,3 0 0 1 13.5,14.5 H4 M6.6,11.8 L3.8,14.5 L6.6,17.2";

    // La plantilla de los botones de icono: nuestro dibujo si lo hay, y si no el texto tal cual
    public static DataTemplate Plantilla() { return new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(Icono)) }; }

    public class Icono : Decorator
    {
        public Icono() { DataContextChanged += (o, e) => Poner(DataContext as string ?? ""); }

        void Poner(string letra)
        {
            Geometry hay;
            if (!trazos.TryGetValue(letra, out hay)) { Child = new TextBlock { Text = letra }; return; }
            var trazo = Dibujar(hay, new Binding { Source = this, Path = new PropertyPath(TextElement.ForegroundProperty) });
            var caja = new Viewbox { Child = trazo, LayoutTransform = new ScaleTransform(1.2, 1.2) }; // las letras de Segoe llenan su cuadro, y los trazos dejan margen
            caja.SetBinding(WidthProperty, new Binding { Source = this, Path = new PropertyPath(TextElement.FontSizeProperty) });
            Child = caja;
        }
    }

    static Path Dibujar(Geometry que, Binding color)
    {
        var trazo = Iconos.Trazo("");
        trazo.SetBinding(Shape.StrokeProperty, color);
        Rellenar(trazo, que, color);
        return trazo;
    }

    static void Rellenar(Path trazo, Geometry que, Binding color)
    {
        trazo.Data = que;
        if (que != null && que.GetFlattenedPathGeometry().FillRule == FillRule.Nonzero) trazo.SetBinding(Shape.FillProperty, color);
        else trazo.Fill = null;
    }

    // Pone el dibujo encima de la letra de icono y lo cambia cuando ella cambia. Con lado 0, siempre el trazo. Con orbe, las que no tienen dibujo van dentro de una bola de cristal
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
        if (!Puesto || lado == 0) { Trazar(letra, hueco); return; }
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
        var color = new Binding("Foreground") { Source = letra };
        var trazo = Dibujar(null, color);
        double lado = Math.Max(17, letra.FontSize * 1.2);
        var caja = new Viewbox { Width = lado, Height = lado, Child = trazo };
        hueco.Children.Add(caja);
        hueco.Children.Add(letra);
        AlCambiar(letra, (o, e) =>
        {
            Geometry hay;
            trazos.TryGetValue(letra.Text, out hay);
            hueco.Visibility = letra.Visibility;
            Rellenar(trazo, hay, color);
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
