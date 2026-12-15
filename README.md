# Notch

Cambia la parte derecha de la barra de tareas de Windows 11 por una propia: música, red, volumen, batería, hora y notificaciones.

Al pasar el ratón por la música suben los controles. Al pasarlo por la hora suben el calendario, el volumen y las últimas notificaciones.

## Uso

    powershell -ExecutionPolicy Bypass -File compilar.ps1

Compila con lo que ya trae Windows y lo abre. No hay que instalar nada ni se modifica Windows: es una ventana colocada encima de la barra. Al cerrarla vuelve la de siempre.

- Rueda del ratón encima para el volumen.
- Clic en la hora para las notificaciones de Windows, y en la red o la batería para los ajustes rápidos.
- Clic derecho para abrirlo al encender el PC o cerrarlo.
- La música se quita si no suena nada, tras 5 minutos en pausa o si los iconos no dejan hueco.
