# Notch

Una barra de tareas propia para Windows 11, con la música, la batería, el sonido y las notificaciones a mano. Va encima de la de Windows y, si la cierras, vuelve la de siempre.

**[Descargar la última versión](https://github.com/JaviBoom/notch/releases/latest)** · Windows 11 · gratis · en pruebas

![La barra con el panel de música abierto: carátula, controles, progreso y la letra de la canción](capturas/musica.png)

## Qué hace

Cada icono abre su propio panel al pasar el ratón o al pulsarlo.

![Los paneles de calendario, batería, notificaciones, sonido y red](capturas/paneles.png)

| Panel | Qué tiene |
| --- | --- |
| Música | Controles, progreso, volumen y la letra al ritmo de la canción. Al pulsar la carátula se abre el programa que suena. |
| Hora | Calendario, tus próximas citas de Google Calendar, el tiempo y un temporizador de estudio: 25 minutos y 5 de descanso, con la cuenta atrás en la barra y lo que llevas hoy y en la semana. |
| Batería | Carga, tiempo que queda, brillo, modo de energía, ahorro siempre que no haya cable y no apagar la pantalla durante 2 horas. |
| Sonido | Volumen, salida (cascos, altavoces...), batería de los cascos Bluetooth y silenciar el micrófono. |
| Red | Conexión, wifi y Bluetooth. |
| Avisos | Notificaciones agrupadas, con el icono de su programa. Al pulsar una se abre. |
| Equipo | Uso del procesador, la memoria y el disco, y los programas que más memoria gastan, con un botón para cerrarlos. También expulsa los USB y recorta la pantalla. |
| Claude | Lo que llevas gastado de Claude Code en las 5 horas y en la semana, y cuándo se renueva. Solo sale si lo activas. |

Y además:

- Al cambiar el volumen, el brillo, la canción o la salida de audio, o al poner el cargador, lo cuenta un momento en el sitio de la música.
- También avisa al acabar una descarga o conectar un USB (al pulsar el aviso se abre), con Bloq Mayús y el modo avión, si a los cascos les queda poco y 15 minutos antes de una cita.
- Un punto sobre el altavoz dice si algún programa usa el micrófono (naranja) o la cámara (verde). En el panel de sonido pone cuál.
- Con un juego, un vídeo o una presentación a pantalla completa se esconde y casi no trabaja.
- Sin cable o con el ahorro de energía se quitan las animaciones, para gastar menos.
- Se adapta al tema claro y al oscuro.

Las capturas son de la interfaz de verdad, con datos inventados.

## Descargar

Está en pruebas: de momento solo se ha probado en un portátil con Windows 11 de 64 bits en español. En otro idioma puede que algo no salga, como los puntos de las ventanas abiertas.

1. Baja el zip de la [última versión](https://github.com/JaviBoom/notch/releases/latest) y descomprímelo en una carpeta que no vayas a mover.
2. Abre `Notch.exe`. No hay que instalar nada.

El programa no está firmado, así que Windows puede avisar o no dejar abrirlo. Si no te fías del zip, el código está aquí entero y lo puedes compilar tú. Si lo bloquea el Control inteligente de aplicaciones, compilarlo tampoco sirve: no merece la pena quitar esa protección solo por esto.

Es una ventana colocada encima de la barra, y al cerrarla vuelve la de siempre. Lo que se cambia en los paneles (volumen, brillo, wifi, modo de energía, ahorro con batería) sí son ajustes de Windows y se quedan puestos.

Para quitarlo: desactiva "Ahorrar siempre con batería" si lo habías puesto, desmarca "Abrir al encender el PC" con el clic derecho, ciérralo y borra la carpeta.

Si algo falla, cuéntalo en las [issues](https://github.com/JaviBoom/notch/issues) con tu versión de Windows. Junto al programa puede haber un `errores.log`: míralo antes de pegarlo, que las issues son públicas.

## Uso

- Rueda del ratón encima para el volumen.
- Clic derecho para abrirlo al encender el PC o cerrarlo.
- Para ver tu Google Calendar: en su web, Configuración, tu calendario, "Integrar el calendario", copia la dirección secreta en formato iCal. Luego clic derecho en la barra y marca "Mi calendario". Esa dirección deja leer tu calendario a quien la tenga: no la compartas.
- Para ver el tiempo: `Notch.exe --ciudad "Madrid"`. Sale en un minuto.
- Para ver lo gastado de Claude Code: haz que tu `statusLine` guarde en `.claude\limites.json`, en tu carpeta de usuario, el objeto `rate_limits` que recibe. Se actualiza al usar Claude Code.
- La música se quita si no suena nada, tras 5 minutos en pausa o si los iconos no dejan hueco.

## Compilar

    powershell -ExecutionPolicy Bypass -File compilar.ps1

Compila con lo que ya trae Windows y lo abre.

## Privacidad

Las notificaciones solo se enseñan: ni se guardan ni se mandan a ningún sitio. El programa solo pide tres cosas a internet, y las dos últimas solo si las activas: la letra, el tiempo y tu calendario.

La letra va a [LRCLIB](https://lrclib.net), mandando el título y el artista. Solo lo hace al abrir el panel de música y si parece una canción (tiene artista y dura entre 30 segundos y 12 minutos).

El tiempo se pide a [Open-Meteo](https://open-meteo.com), con el nombre de la ciudad al ponerla y después con su posición aproximada. El calendario se lee directamente de la dirección que pongas, que se guarda en tu PC.
