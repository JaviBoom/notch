# Notch

Una barra de tareas propia para Windows 11: iconos, música, red, volumen, batería, hora y notificaciones.

Cada icono abre su propio panel al pasar el ratón o al pulsarlo:

- Música: controles, progreso, volumen y la letra al ritmo de la canción. El icono de la esquina de la carátula dice qué programa suena, y al pulsar la carátula se abre.
- Red: conexión, wifi y Bluetooth.
- Sonido: volumen y salida (cascos, altavoces...), con la batería de los cascos Bluetooth, y silenciar el micrófono.
- Batería: carga, tiempo que queda, brillo, modo de energía y ahorro siempre que no haya cable.
- Hora: calendario y temporizador de estudio (25 minutos y 5 de descanso).
- Avisos: notificaciones agrupadas. Al pulsar una se abre su programa.

Al cambiar el volumen, el brillo, la canción o la salida de audio, o al poner el cargador, lo cuenta un momento en el sitio de la música. Anterior, pausa y siguiente están también en la propia barra.

Con un juego, un vídeo o una presentación a pantalla completa se esconde y casi no trabaja. Sin cable o con el ahorro de energía se quitan las animaciones. Se adapta al tema claro y al oscuro.

La letra viene de [LRCLIB](https://lrclib.net): solo se pide al abrir el panel de música y si parece una canción (tiene artista y dura entre 30 segundos y 12 minutos), mandando el título y el artista.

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
- La música se quita si no suena nada, tras 5 minutos en pausa o si los iconos no dejan hueco.

## Compilar

    powershell -ExecutionPolicy Bypass -File compilar.ps1

Compila con lo que ya trae Windows y lo abre.
