using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

// Icono y panel de Bluetooth. En la barra solo sale si el PC tiene y queda sitio; si no, se cambia en el panel de la red
partial class Notch
{
    const double AnchoBluetooth = 19; // lo mismo que se le da al dibujarlo
    Radio bluetooth;

    async void LeerBluetooth()
    {
        try
        {
            var radio = (await Radio.GetRadiosAsync().Esperar()).FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
            if (bluetooth != null) bluetooth.StateChanged -= CambioBluetooth;
            bluetooth = radio;
            if (radio != null) radio.StateChanged += CambioBluetooth;
            bool puesto = radio != null && radio.State == RadioState.On;
            PintarRadio(El<Button>("CambiarBluetooth"), radio);
            El<Button>("CambiarBluetooth").Content = puesto ? Idioma.Tr("Apagar") : Idioma.Tr("Encender");
            zonas[Vista.Bluetooth].Child.Opacity = puesto ? 1 : 0.4;
            Colocar();
            if (vista != Vista.Bluetooth) return;

            string estado = puesto ? "" : Idioma.Tr("Apagado");
            if (puesto)
            {
                var clasicos = await DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)).Esperar();
                var nuevos = await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)).Esperar();
                var cargas = await Cargas();
                var nombres = clasicos.Concat(nuevos).Select(d => d.Name).Where(n => n != "").Distinct().Select(n => { string carga = CargaDe(n, cargas); return carga == null ? n : n + ", " + carga; }).ToList();
                estado = nombres.Count == 0 ? Idioma.Tr("Nada conectado") : string.Join("\n", nombres);
            }
            El<TextBlock>("EstadoBluetooth").Text = estado;
        }
        catch (Exception) { } // se está encendiendo o apagando: avisa otra vez al terminar
    }

    void CambioBluetooth(Radio radio, object nada) { win.Dispatcher.BeginInvoke(new Action(LeerBluetooth)); }
}
