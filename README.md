# Notch

Una barra de tareas propia para Windows 11: iconos, música, red, volumen, batería, hora y notificaciones.

Cada icono abre su propio panel al pasar el ratón o al pulsarlo:

- Música: controles, progreso, volumen y la letra al ritmo de la canción.
- Red: conexión, wifi y Bluetooth.
- Sonido: volumen y salida (cascos, altavoces...), con la batería de los cascos Bluetooth.
- Batería: carga, tiempo que queda y brillo.
- Hora: calendario y temporizador de estudio (25 minutos y 5 de descanso).
- Avisos: notificaciones agrupadas. Al pulsar una se abre su programa.

Al cambiar el volumen, el brillo, la canción o la salida de audio, o al poner el cargador, lo cuenta un momento en el sitio de la música.

La letra viene de [LRCLIB](https://lrclib.net): solo se pide al abrir el panel de música, mandando el título y el artista.

## Uso

    powershell -ExecutionPolicy Bypass -File compilar.ps1

Compila con lo que ya trae Windows y lo abre. No hay que instalar nada ni se modifica Windows: es una ventana colocada encima de la barra. Al cerrarla vuelve la de siempre.

- Rueda del ratón encima para el volumen.
- Clic derecho para abrirlo al encender el PC o cerrarlo.
- La música se quita si no suena nada, tras 5 minutos en pausa o si los iconos no dejan hueco.
