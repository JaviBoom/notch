using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

// Estilo Frutiger Aero: cristal azul y verde agua con brillo. Todo son degradados fijos, así que no gasta más que el normal
static class Aero
{
    public static readonly bool Puesto = (int)(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Notch", "Aero", 0) ?? 0) == 1;

    // El brillo de arriba acaba en seco, como en Windows 7. Debajo es oscuro para que las letras se lean
    const string Pinceles = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
      <DrawingBrush x:Key='PanelFondo' Stretch='Fill'>
        <DrawingBrush.Drawing>
          <DrawingGroup ClipGeometry='M0,0 H100 V100 H0 Z'>
            <GeometryDrawing Geometry='M0,0 H100 V100 H0 Z'><GeometryDrawing.Brush>
              <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#FA1A5480' Offset='0'/><GradientStop Color='#FA0C3557' Offset='0.45'/><GradientStop Color='#FA0A3F52' Offset='1'/></LinearGradientBrush>
            </GeometryDrawing.Brush></GeometryDrawing>
            <GeometryDrawing Geometry='M0,0 H100 V100 H0 Z'><GeometryDrawing.Brush>
              <RadialGradientBrush Center='0.85,1.1' GradientOrigin='0.85,1.1' RadiusX='0.9' RadiusY='0.7'><GradientStop Color='#8034D6A0' Offset='0'/><GradientStop Color='#0034D6A0' Offset='1'/></RadialGradientBrush>
            </GeometryDrawing.Brush></GeometryDrawing>
            <GeometryDrawing Geometry='M0,0 H100 V20 Q50,34 0,26 Z'><GeometryDrawing.Brush>
              <LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#42FFFFFF' Offset='0'/><GradientStop Color='#14FFFFFF' Offset='1'/></LinearGradientBrush>
            </GeometryDrawing.Brush></GeometryDrawing>
          </DrawingGroup>
        </DrawingBrush.Drawing>
      </DrawingBrush>
      <LinearGradientBrush x:Key='PanelBorde' StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#C0D8F4FF' Offset='0'/><GradientStop Color='#5078C8E8' Offset='1'/></LinearGradientBrush>
      <LinearGradientBrush x:Key='IslaFondo' StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#3A7CA8' Offset='0'/><GradientStop Color='#1C567F' Offset='0.48'/><GradientStop Color='#0B3A5C' Offset='0.5'/><GradientStop Color='#0F5A6B' Offset='1'/></LinearGradientBrush>
      <LinearGradientBrush x:Key='Encendido' StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#6CC4F5' Offset='0'/><GradientStop Color='#2F8FD8' Offset='0.48'/><GradientStop Color='#0A6CC4' Offset='0.5'/><GradientStop Color='#1C9CE0' Offset='1'/></LinearGradientBrush>
      <LinearGradientBrush x:Key='Apagado' StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#40FFFFFF' Offset='0'/><GradientStop Color='#22FFFFFF' Offset='0.48'/><GradientStop Color='#12FFFFFF' Offset='0.5'/><GradientStop Color='#24FFFFFF' Offset='1'/></LinearGradientBrush>
      <SolidColorBrush x:Key='Gris' Color='#CFE3EC'/>
    </ResourceDictionary>";

    static readonly ResourceDictionary pinceles = Puesto ? (ResourceDictionary)XamlReader.Parse(Pinceles) : null;

    public static Brush Pincel(string cual, Color normal) { return Puesto ? (Brush)pinceles[cual] : new SolidColorBrush(normal); }

    // Los grises y el rojo del estilo normal no se leen sobre el cristal
    public static string Ajustar(string xaml) { return !Puesto ? xaml : xaml.Replace("#A6A6A6", "#CFE3EC").Replace("#8A8A8A", "#B4D0DC").Replace("Foreground=\"#FF453A\"", "Foreground=\"#FF9A8C\""); }

    public static void Vestir(ResourceDictionary recursos)
    {
        if (Puesto) foreach (var clave in pinceles.Keys) recursos[clave] = pinceles[clave];
    }
}
