# Notch

[Read this in English](README.en.md)

Una barra de tareas propia para Windows 11, con la música, la batería, el sonido y las notificaciones a mano. Va encima de la de Windows y, si la cierras, vuelve la de siempre.

**[Descargar la última versión](https://github.com/JaviBoom/notch/releases/latest)** · Windows 11 · gratis · en pruebas

![La barra con el panel de música abierto: carátula, controles, progreso y la letra de la canción](capturas/musica.png)

## Qué hace

Cada icono abre su propio panel al pasar el ratón o al pulsarlo.

![Los paneles de calendario, batería, notificaciones, sonido y red](capturas/paneles.png)

| Panel | Qué tiene |
| --- | --- |
| Música | Controles, progreso, volumen y la letra al ritmo de la canción. Al pulsar la carátula se abre el programa que suena. |
| Hora | Calendario, tus próximas citas de Google Calendar, el tiempo y un temporizador de estudio: 25 minutos y 5 de descanso, o 50 y 10 (pulsa el texto para cambiarlo), con la cuenta atrás en la barra y lo que llevas hoy y en la semana. |
| Batería | Carga, tiempo que queda, brillo, modo de energía, ahorro siempre que no haya cable y no apagar la pantalla durante 2 horas. En un PC sin batería, el brillo del monitor (si deja cambiarlo desde el PC) y lo de no apagar la pantalla están en el panel del equipo. |
| Sonido | Volumen general y de cada aplicación, salida (cascos, altavoces...), batería de los cascos Bluetooth y silenciar el micrófono. |
| Bluetooth | Encenderlo o apagarlo y lo que hay conectado, con su batería. El icono sale si hay sitio; si no, se cambia en el de la red. |
| Red | Conexión, lo que baja y sube ahora mismo, wifi y Bluetooth. |
| Avisos | Notificaciones agrupadas, con el icono de su programa. Al pulsar una se abre. |
| Equipo | Uso del procesador, la memoria y el disco, y los programas que más memoria gastan, con un botón para cerrarlos. También expulsa los USB y recorta la pantalla. |
| Mesa | Lo último que has copiado, archivos que dejas a mano para sacarlos luego en otro programa, notas, recordatorios ("en 20 min sacar la pizza", "a las 18:30 entreno") y copiar el texto de un trozo de pantalla. |
| Claude | Lo que llevas gastado de Claude Code en las 5 horas y en la semana, y cuándo se renueva. Solo sale si lo activas. |

Y además:

- Al cambiar el volumen, el brillo, la canción o la salida de audio, o al poner el cargador, lo cuenta un momento en el sitio de la música.
- También avisa al acabar una descarga o conectar un USB (al pulsar el aviso se abre), con Bloq Mayús y el modo avión, si a los cascos les queda poco, 15 minutos antes de una cita y si va a llover en la próxima hora (con el tiempo puesto).
- Si activas lo gastado de Claude, avisa al pasar del 90 % y cuando se renueva.
- Avisa cuando Claude Code acaba algo que le ha llevado más de un minuto.
- Si lo activas en los Ajustes y tienes [gh](https://cli.github.com) con la sesión iniciada, dice si lo último que has subido a GitHub ha pasado sus pruebas o ha fallado. Al pulsar el aviso se abre.
- Si lo activas en los Ajustes, la letra de la canción va saliendo en la propia barra, debajo del título.
- En vídeos y audios de más de 12 minutos, el panel de música tiene botones de atrás 10 segundos y adelante 30.
- Avisa si quedan menos de 10 GB en el disco de Windows.
- Un punto sobre el altavoz dice si algún programa usa el micrófono (naranja) o la cámara (verde). En el panel de sonido pone cuál.
- Con un juego, un vídeo o una presentación a pantalla completa se esconde y casi no trabaja.
- Sin cable o con el ahorro de energía se quitan las animaciones, para gastar menos.
- Se adapta al tema claro y al oscuro.
- En los Ajustes se puede poner un estilo Frutiger Aero: un brillo suave sobre el negro y sus propios iconos.
- Con la ciudad puesta, el calendario enseña el tiempo de los próximos siete días.
- Aleatorio y repetir, si el reproductor deja cambiarlos.
- Si hay dos reproductores abiertos, el panel de música tiene un botón para pasar de uno a otro.
- El panel de red dice si hay una VPN conectada.
- Cronómetro, además del temporizador: se cambia pulsando su texto en el calendario.
- Silenciar el micrófono con Ctrl+Alt+M desde cualquier programa (se enciende en los Ajustes).
- Copiar un color de la pantalla, desde el icono del portapapeles.
- Salud de la batería: cuánto le cabe comparado con cuando era nueva.
- Puede avisar cuando la batería llega al 80 %, para desenchufarla.

Las capturas son de la interfaz de verdad, con datos inventados.

## Descargar

Está en pruebas: de momento solo se ha probado en dos PC, un portátil y un sobremesa, con Windows 11 de 64 bits en español. Necesita la barra de tareas normal de Windows 11, siempre a la vista: no funciona con «Ocultar automáticamente» ni con programas que la cambien. En un Windows en otro idioma sale en inglés, y puede que falten cosas, como los puntos de las ventanas abiertas. El idioma se puede elegir en los Ajustes.

1. Baja el zip de la [última versión](https://github.com/JaviBoom/notch/releases/latest) y descomprímelo en una carpeta que no vayas a mover.
2. Abre `Notch.exe`. No hay que instalar nada. La primera vez salen los Ajustes.

![La ventana de Ajustes](capturas/ajustes.png)

El programa no está firmado, así que Windows puede avisar o no dejar abrirlo. Si no te fías del zip, el código está aquí entero y lo puedes compilar tú. Si lo bloquea el Control inteligente de aplicaciones, compilarlo tampoco sirve: no merece la pena quitar esa protección solo por esto.

Es una ventana colocada encima de la barra, y al cerrarla vuelve la de siempre. Lo que se cambia en los paneles (volumen, brillo, wifi, modo de energía, ahorro con batería) sí son ajustes de Windows y se quedan puestos.

Para quitarlo: desactiva "Ahorrar siempre con batería" si lo habías puesto, desmarca en los Ajustes "Abrir al encender el PC" y los iconos, ciérralo y borra la carpeta. Las notas están aparte, en `%LocalAppData%\Notch`.

Si algo falla, cuéntalo en las [issues](https://github.com/JaviBoom/notch/issues) con tu versión de Windows. Junto al programa puede haber un `errores.log`: míralo antes de pegarlo, que las issues son públicas.

## Uso

- Rueda del ratón encima para el volumen, y botón central sobre la música para pausar.
- Doble clic en un hueco vacío de la barra para ver el escritorio, y otra vez para volver.
- Con «Cerrar ventanas con el botón central» marcado en los Ajustes, pulsar un icono con la rueda cierra la última ventana que usaste de ese programa. Sin marcar, Windows abre otra ventana, como siempre.
- Clic derecho en la hora o en la música para abrir los Ajustes o cerrarlo. Si ya está abierto, abrir otra vez `Notch.exe` o su icono también lleva a los Ajustes.
- Para ver tu Google Calendar: en su web, Configuración, tu calendario, "Integrar el calendario", copia la dirección secreta en formato iCal. Luego pégala en los Ajustes. Esa dirección deja leer tu calendario a quien la tenga: no la compartas.
- Para ver el tiempo: escribe tu ciudad en los Ajustes.
- Para enterarte de las versiones nuevas: marca en los Ajustes «Avisar de versiones nuevas». Solo avisa, no se instala nada sola.
- Para que avise cuando Claude Code espera tu permiso, añade a su `settings.json`: `"hooks": {"Notification": [{"matcher": "permission_prompt", "hooks": [{"type": "command", "command": "mkdir -p \"$LOCALAPPDATA/Notch\" && cat > \"$LOCALAPPDATA/Notch/claude.json\""}]}]}`. Tarda unos segundos y solo avisa si no estás en la terminal.
- Para ver lo gastado de Claude Code: haz que tu `statusLine` guarde en `.claude\limites.json`, en tu carpeta de usuario, el objeto `rate_limits` que recibe. Se actualiza al usar Claude Code.
- La música se quita si no suena nada, tras 5 minutos en pausa o si los iconos no dejan hueco.

## Compilar

    powershell -ExecutionPolicy Bypass -File compilar.ps1

Compila con lo que ya trae Windows y lo abre.

## Privacidad

Las notificaciones solo se enseñan: ni se guardan ni se mandan a ningún sitio. Para saber cuándo acaba Claude Code se mira el final de sus registros en tu PC, y tampoco sale de ahí. El programa solo pide cinco cosas a internet, y las cuatro últimas solo si las activas: la letra, el tiempo, tu calendario, si hay una versión nueva (una vez al día, a GitHub) y el estado de lo que subes a GitHub, que lo pregunta `gh` con su propia sesión.

Lo que copias se queda en la memoria mientras el programa está abierto: no se guarda en disco, y no se coge lo que los gestores de contraseñas marcan como privado. Las notas y la lista de archivos sí se guardan, en `%LocalAppData%\Notch`. El texto de la pantalla lo lee Windows en tu PC.

La letra va a [LRCLIB](https://lrclib.net), mandando el título y el artista. Solo lo hace al abrir el panel de música (o con cada canción, si activas la letra en la barra) y si parece una canción (tiene artista y dura entre 30 segundos y 12 minutos).

El tiempo se pide a [Open-Meteo](https://open-meteo.com), con el nombre de la ciudad al ponerla y después con su posición aproximada. El calendario se lee directamente de la dirección que pongas, que se guarda en tu PC.

## Licencia

[MIT](LICENSE): puedes usarla, cambiarla y compartirla, manteniendo el aviso con el autor.
