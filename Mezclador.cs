using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

// El volumen de cada programa que tiene el sonido abierto, y lo que baja y sube la red
partial class Notch
{
    async void LeerAplicaciones()
    {
        List<Sesiones.App> apps;
        try { apps = await Task.Run(() => Sesiones.Leer()); }
        catch (Exception) { return; } // se ha cerrado una o se ha cambiado la salida mientras se leía
        var lista = El<StackPanel>("Aplicaciones");
        lista.Children.Clear();
        foreach (var a in apps.Take(5))
        {
            var app = a;
            var fila = new DockPanel { Margin = new Thickness(0, 3, 0, 3), Opacity = a.Mudo ? 0.4 : 1 };
            fila.Children.Add(new TextBlock { Text = a.Nombre, ToolTip = a.Nombre, Width = 110, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var barrita = new Slider { Maximum = 100, Value = a.Volumen * 100, Margin = new Thickness(6, 0, 0, 0) };
            System.Windows.Automation.AutomationProperties.SetName(barrita, Idioma.Tr("Volumen de ") + a.Nombre);
            Arrastrable(barrita);
            barrita.ValueChanged += (o, e) => { fila.Opacity = 1; Sesiones.Poner(app.Proceso, (float)(e.NewValue / 100)); };
            fila.Children.Add(barrita);
            lista.Children.Add(fila);
        }
        Ver("TituloAplicaciones", apps.Count > 0);
    }

    // ---- Velocidad de la red: solo con su panel abierto

    NetworkInterface tarjeta;
    long bajadoAntes, subidoAntes;
    DateTime redAntes;

    async void EmpezarVelocidad()
    {
        tarjeta = null;
        El<TextBlock>("VelocidadRed").Text = " ";
        try
        {
            tarjeta = await Task.Run(() => NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0));
            redAntes = DateTime.MinValue;
            LeerVelocidad();
        }
        catch (NetworkInformationException) { } // está cambiando de red
    }

    void LeerVelocidad()
    {
        if (tarjeta == null) return;
        try
        {
            var s = tarjeta.GetIPStatistics();
            var ahora = DateTime.UtcNow;
            double segundos = (ahora - redAntes).TotalSeconds;
            if (redAntes != DateTime.MinValue && segundos > 0)
                El<TextBlock>("VelocidadRed").Text = Idioma.Tr("Baja ") + Velocidad((s.BytesReceived - bajadoAntes) / segundos) + Idioma.Tr(", sube ") + Velocidad((s.BytesSent - subidoAntes) / segundos);
            bajadoAntes = s.BytesReceived; subidoAntes = s.BytesSent; redAntes = ahora;
        }
        catch (NetworkInformationException) { tarjeta = null; El<TextBlock>("VelocidadRed").Text = " "; } // se ha desconectado
    }

    static string Velocidad(double bytes)
    {
        bytes = Math.Max(0, bytes);
        return bytes < 1048576 ? (bytes / 1024).ToString("0", Es) + " KB/s" : (bytes / 1048576).ToString("0.0", Es) + " MB/s";
    }
}

static class Sesiones
{
    public class App { public string Proceso, Nombre; public float Volumen; public bool Mudo; }

    // Un programa puede tener varias (cada pestaña del navegador, por ejemplo): salen como una sola
    public static List<App> Leer()
    {
        var todas = new List<App>();
        Recorrer((proceso, nombre, v) =>
        {
            float n; bool m;
            v.GetMasterVolume(out n); v.GetMute(out m);
            todas.Add(new App { Proceso = proceso, Nombre = nombre, Volumen = n, Mudo = m });
        });
        return todas.GroupBy(a => a.Proceso).Select(g => g.First()).OrderBy(a => a.Nombre).ToList();
    }

    public static void Poner(string proceso, float volumen)
    {
        var nada = Guid.Empty;
        try { Recorrer((p, n, v) => { if (p == proceso) { v.SetMasterVolume(volumen, ref nada); v.SetMute(false, ref nada); } }); }
        catch (Exception) { } // se acaba de cerrar
    }

    static void Recorrer(Action<string, string, ISimpleAudioVolume> que)
    {
        Audio.Abrir<IAudioSessionManager2>(gestor =>
        {
            IAudioSessionEnumerator lista;
            gestor.GetSessionEnumerator(out lista);
            try
            {
                int cuantas;
                lista.GetCount(out cuantas);
                for (int i = 0; i < cuantas; i++)
                {
                    IAudioSessionControl2 s;
                    lista.GetSession(i, out s);
                    try
                    {
                        int estado; uint id;
                        s.GetState(out estado);
                        s.GetProcessId(out id);
                        if (estado == 2 || id == 0) continue; // terminada, o los sonidos de Windows
                        try
                        {
                            using (var p = Process.GetProcessById((int)id)) que(p.ProcessName, Equipo.DeProceso(p.ProcessName, p).Nombre, (ISimpleAudioVolume)s);
                        }
                        catch (ArgumentException) { } // ese programa ya se ha cerrado
                    }
                    finally { Marshal.ReleaseComObject(s); }
                }
            }
            finally { Marshal.ReleaseComObject(lista); }
        });
    }
}

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2
{
    void A(); void B(); // sin usar, guardan el sitio
    void GetSessionEnumerator(out IAudioSessionEnumerator lista);
}

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator
{
    void GetCount(out int n);
    void GetSession(int i, out IAudioSessionControl2 s);
}

[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2
{
    void GetState(out int estado);
    void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J(); void K(); // sin usar, guardan el sitio
    void GetProcessId(out uint id);
}

[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISimpleAudioVolume
{
    void SetMasterVolume(float n, ref Guid g);
    void GetMasterVolume(out float n);
    void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g);
    void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}
