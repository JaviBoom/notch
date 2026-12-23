# Notch

[Léelo en español](README.md)

A custom taskbar for Windows 11 that keeps your music, battery, sound and notifications close at hand. It sits on top of the Windows taskbar, and the original comes back when you close it.

**[Download the latest version](https://github.com/JaviBoom/notch/releases/latest)** · Windows 11 · free · in testing

![The bar with the music panel open: cover, controls, progress and lyrics](capturas/musica.png)

On a Windows that is not in Spanish, the bar shows up in English. The screenshots are from the Spanish version.

## What it does

Each icon opens its own panel when you hover over it or click it.

![The calendar, battery, notifications, sound and network panels](capturas/paneles.png)

| Panel | What's in it |
| --- | --- |
| Music | Controls, progress, volume and synced lyrics. Click the cover to open the app that is playing. With two players open, a button switches between them. |
| Clock | Calendar, your next Google Calendar events, the weather, a study timer and a stopwatch. |
| Battery | Charge, time left, battery health, brightness, power mode, and keeping the screen on for 2 hours. |
| Sound | Volume for the PC and for each app, output device, Bluetooth headphone battery and muting the microphone. |
| Network | Connection, current speed, whether a VPN is on, Wi-Fi and Bluetooth. |
| Notifications | Grouped, with the icon of their app. Click one to open the app. |
| System | Processor, memory and disk usage, and the apps using the most memory, with a button to close them. It also ejects USB drives. |
| Clipboard | What you copied last, files you want to keep at hand, notes, reminders ("in 20 min take the pizza out", "at 18:30 gym"), and copying text or a color from the screen. |
| Claude | How much of your Claude Code limits you have used. Only shows up if you set it up. |

It also shows a short message when the volume, brightness, song or sound output changes, when a download finishes, when a USB drive is connected and when the battery saver turns on. It hides while a game, video or presentation is full screen.

## Download

It is still being tested: so far only on one laptop, with 64-bit Windows 11 in Spanish.

1. Download the zip from the [latest version](https://github.com/JaviBoom/notch/releases/latest) and unzip it into a folder you won't move.
2. Open `Notch.exe`. There is nothing to install.

The app is not signed, so Windows may warn you or refuse to open it. If you'd rather not trust the zip, all the code is here and you can build it yourself with `compilar.ps1`. If Smart App Control blocks it, building it won't help either, and it isn't worth turning that protection off just for this.

What you change in the panels (volume, brightness, Wi-Fi, power mode) are real Windows settings, and they stay that way after you close the bar.

To remove it: turn off "Always save when on battery" if you had turned it on, right-click the bar and untick "Open when the PC starts", close it and delete the folder. Notes are kept separately, in `%LocalAppData%\Notch`.

If something goes wrong, tell me in the [issues](https://github.com/JaviBoom/notch/issues) along with your Windows version. There may be an `errores.log` file next to the app: read it before pasting it, because issues are public.

## How to use it

- Scroll over the right side to change the volume. Middle-click the music to pause it.
- Right-click the right side for the options.
- Double-click an empty part of the bar to show the desktop, and again to go back.
- Tick "Close windows with the middle button" and middle-clicking an icon closes the last window you used from that app.
- For the weather: `Notch.exe --ciudad "London"`. It shows up within a minute.
- To choose the language: `Notch.exe --idioma en` or `Notch.exe --idioma es`, then close the bar and open it again.
- For Google Calendar: in its website, go to Settings, your calendar, "Integrate calendar", and copy the secret address in iCal format. Then right-click the bar and tick "My calendar". Anyone with that address can read your calendar, so don't share it.

## Privacy

Notifications are only displayed: they are not stored or sent anywhere. What you copy stays in memory while the app is open and is never written to disk. Notes and the list of files are saved on your PC.

The app only goes online for this:

- **Lyrics:** the title and artist go to [LRCLIB](https://lrclib.net) when you open the music panel, or with every song if you turn on lyrics on the bar.
- **Weather**, if you set a city: the city name and then its approximate position go to [Open-Meteo](https://open-meteo.com).
- **Calendar**, if you add it: it is read straight from the address you give.
- **GitHub**, if you turn it on: `gh` asks with its own session.

## License

[MIT](LICENSE): you can use it, change it and share it, as long as you keep the notice with the author.
