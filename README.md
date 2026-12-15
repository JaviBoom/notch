# Notch

Una raya fina arriba de la pantalla, en Windows 11, que marca por dónde va la canción. Al cambiar de tema asoma el título y al pasar el ratón se abre con la carátula, los controles, el progreso y el volumen.

Funciona con cualquier reproductor que avise a Windows de lo que suena (Spotify, YouTube en el navegador...).

## Uso

    powershell -ExecutionPolicy Bypass -File compilar.ps1

Compila con lo que ya trae Windows y lo abre. No hay que instalar nada.

- Arrastrar para moverlo a un lado.
- Rueda del ratón encima para el volumen.
- Clic derecho para dejar el título siempre a la vista o solo la raya, centrarlo, abrirlo al encender el PC o cerrarlo.
- Clic en la hora para ver el calendario. Sin música (o tras 5 minutos en pausa) sale directamente.
- Avisa al enchufar el cargador y cuando la batería baja al 20 % y al 10 %.
- Se esconde con algo a pantalla completa.
