# Notch

Cambia la parte derecha de la barra de tareas de Windows 11 por una propia: música, red, volumen, batería, hora y notificaciones.

Cada icono abre su propio panel al pasar el ratón o al pulsarlo:

- Música: controles, progreso y volumen.
- Red: conexión, wifi y Bluetooth.
- Sonido: volumen y salida (cascos, altavoces...).
- Batería: carga, tiempo que queda y brillo.
- Hora: calendario.
- Avisos: notificaciones, que se pueden borrar.

## Uso

    powershell -ExecutionPolicy Bypass -File compilar.ps1

Compila con lo que ya trae Windows y lo abre. No hay que instalar nada ni se modifica Windows: es una ventana colocada encima de la barra. Al cerrarla vuelve la de siempre.

- Rueda del ratón encima para el volumen.
- Clic derecho para abrirlo al encender el PC o cerrarlo.
- La música se quita si no suena nada, tras 5 minutos en pausa o si los iconos no dejan hueco.
