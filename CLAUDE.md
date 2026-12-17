# Notch

Barra de tareas propia para Windows 11, puesta encima de la de verdad. WPF en C# 5, compilado con el `csc.exe` de .NET Framework (sin SDK).

## Estado (17 dic 2026, v0.15.0)

- Pasó de ser un notch arriba a ir en la barra de tareas, porque arriba tapaba las pestañas. El notch de arriba es la versión 0.4.0 del historial.
- Funciona en el portátil.
- Sin probar en el sobremesa (sin batería y quizá con otra resolución).
- Cada zona tiene su propio panel: a Javier no le gusta el menú conjunto de Windows.
- Pendientes en las issues.
- El repo es público: nada privado en commits, aquí ni en las issues. La descarga es un zip con `Notch.exe` en las releases, compilado del commit que se publica.
- Por comprobar en otro PC: las notificaciones. Solo se mira si hay permiso (`GetAccessStatus`), nunca se pide, así que puede que ahí salga siempre "No hay nada nuevo".

## Cómo va

- La isla (`Avisar`) sale en el sitio de la música un par de segundos: canción nueva, volumen, brillo, cargador y cambio de salida de audio. Volumen, brillo y salida llegan por avisos de Windows, sin preguntar cada poco.
- El cartel de volumen y brillo de Windows se deja minimizado mientras nuestra barra se ve (`CartelDeWindows`), para que no salga repetido. Vuelve a pantalla completa y al cerrar Notch; si se mata el proceso a la fuerza no, hasta abrirlo otra vez. Ese cartel también lo usa Windows para otras cosas, como el modo avión.
- Pulsar una notificación trae la ventana de su programa, o lo abre, y la borra. No puede ir al chat concreto: Windows no lo permite desde otro programa.
- Letra: LRCLIB, una vez por canción y solo con el panel abierto. Se elige la que dura lo mismo (4 s de margen); si no hay, no sale nada. Solo se pregunta si hay artista y dura entre 30 s y 12 min, para no mandar fuera los títulos de cualquier vídeo.
- Batería de los cascos: la da Windows en el aparato "Hands-Free" (`ClaveCarga`). Se lee al abrir el panel de sonido o al cambiar de salida.
- Temporizador: en la tira solo cabe la cuenta atrás, sin texto. Se pierde si se cierra Notch, pero no si se reinicia solo. A pantalla completa suena y el aviso sale al volver.
- Gasto (15 dic, de un núcleo): sin cable y con música, 1,4-2 % en reposo, con picos del 6-9 % al cambiar mucho de ventana; con cable y música, 2-4 %. El 0,2 % que ponía aquí no se ha vuelto a ver sin cable. Lo caro es repintar: los paneles van en otra ventana, las barritas cambian a saltos sin animación y el brillo de la pila es una pasada suelta cada 8 s. Una animación que no termina obliga a repintar aunque no se mueva nada.

- `Iconos.cs` pinta los iconos de la izquierda encima de los de Windows y deja pasar los clics: abrir, anclar, arrastrar y las miniaturas los lleva la barra de verdad. Si no consigue un icono, deja el hueco transparente. Se quita en el clic derecho de la parte derecha.
- Estilo de los iconos, decidido por Javier: limpio, sin placas ni sombras, y que funcione por encima de todo.
- Con Inicio abierto, Windows sube la barra a una capa (banda 6) a la que no llega ninguna ventana normal, y se queda ahí un rato. Por eso `Win32.Enganchar` hace a la barra dueña de nuestras ventanas. Solo vale si se engancha con la barra en la banda 1; si al arrancar está atascada arriba, `BajarBarra` abre y cierra Inicio.
- En la banda 6 Windows miente: `GetWindow` no da ni el orden ni la dueña. Ahí se sube siempre, sin preguntar. Con multitarea y el escritorio la barra se adelanta aunque estemos enganchados, y por eso se vigila cada 10 ms durante medio segundo tras cada cambio de ventana.
- El hilo de la interfaz no se puede parar: cualquier espera se ve como un parpadeo de la barra de Windows. `GetPixel` sobre la pantalla tarda un fotograma por consulta; para eso está `Colores`.
- En esa capa la barra parece vacía para UI Automation: se lee su ventana interior (`InputSite`).
- Si el Explorador se reinicia, se lleva nuestras ventanas y el programa se vuelve a abrir solo (sin probar).
- No se ven las barras de progreso de descargas ni el número de mensajes que algunos programas ponen en su icono. Hay un punto rojo si tienen notificaciones o piden atención.

- `Barra.Leer` busca los huecos con UI Automation. Si una actualización de Windows cambia los nombres, devuelve null y se queda la barra de Windows.
- Botón de widgets (`WidgetsButton`): la música y los anillos acaban donde empieza. Sin probar con los widgets puestos, en el portátil están quitados.
- Modo avión: se lee del registro (`SystemRadioState`) dos veces por segundo y sale en la isla. Sin probar con la tecla.
- La flecha de iconos ocultos y los iconos de otros programas son los de Windows: no se tapan.
- Al cambiar de canción, Brave se queda sin sesión de medios 1-2 s: `SinMusica` espera 5 s antes de darla por acabada.
- Para ver un panel sin ratón: `Notch.exe --ver musica|red|sonido|bateria|calendario|avisos|equipo|claude` (con el otro cerrado antes).
- Las animaciones continuas (barritas con `Audio.Nivel`, brillo de la batería) solo van con el cargador puesto. Sin él las barritas desaparecen y la pila queda fija. Es decisión de Javier.
- Batería: pila tumbada con el número dentro. Antes fue el icono de Windows y luego una bola de líquido, y ninguna le gustó.
- Arranca con Windows desde el 15 dic en el portátil (clave Run del registro, se cambia en el clic derecho).
- Para cambiar la salida de audio se usa `IPolicyConfig`, que no es oficial: si falla, es por una actualización de Windows.
- Los fallos sueltos quedan en `errores.log`, junto al exe, y la barra sigue abierta.
- Las notificaciones son privadas: no capturarlas ni registrarlas al probar.

## Auditoría del 15 dic (v0.11.0)

- A pantalla completa (juego, vídeo, presentación) la barra se esconde y queda casi dormida: una comprobación por segundo. Con dos pantallas se mira qué hay en la principal. Probado con una ventana de prueba, no con un juego de verdad.
- Ahorro de energía: sin animaciones y pila amarilla. Probado simulándolo.
- Barra clara (tema claro): `Tono` pasa texto e iconos a negro según el color que tenga la barra. Probado simulándolo.
- Al cambiar de pantalla se vuelve a colocar, y si cambia la escala se reinicia, porque Windows no se la cuenta a un programa abierto. Sin probar.
- Enchufado no es cargando: cerca del 100 % o con un límite puesto, Windows para la carga.
- Memoria: en 8 minutos subió de 78 a 94 MB y bajó a 90. No se ha medido durante horas.
- Lo que falta por comprobar a mano está en la issue de pruebas.

## Lo gastado de Claude (v0.15.0)

- Dos barritas junto a los anillos, 5 horas y semana, con lo gastado, igual que en la terminal (decisión de Javier). Naranja desde el 75 %, rojo desde el 90 %.
- No se pregunta a Anthropic ni se tocan credenciales: la barra de estado de Claude Code (`~/.claude/statusline.js`, en el repo de configuración) deja los límites en `~/.claude/limites.json` y `LeerLimites` mira cada 3 s si ha cambiado.
- Solo se actualiza al usar Claude Code en ese PC: lo gastado en la web o en el otro PC no sale hasta entonces. Pasada la hora de renovarse se pone a cero.
- Sin ese archivo no sale nada. Si la música se queda con menos de 200, se quita.

## Extras y calendario (v0.14.0)

- `Extras.cs`: punto de micrófono (naranja) y cámara (verde) sobre el altavoz, descargas, USB con "Expulsar" en el panel del equipo, no apagar la pantalla (2 horas, en el panel de batería), minutos estudiados, cascos con poca batería, Bloq Mayús, recortar la pantalla y el tiempo.
- La isla se puede pulsar solo cuando trae una acción (descarga y USB). Una descarga solo se abre de un clic si es un documento, imagen o similar; los programas se enseñan en su carpeta.
- USB: solo los que Windows da como extraíbles. Un disco duro externo no sale.
- "No apagar la pantalla" está en el panel de batería, así que en el sobremesa no se ve.
- El tiempo necesita ciudad: `Notch.exe --ciudad "Madrid"` (vacío la quita). Va a Open-Meteo con las coordenadas a un decimal.
- `Agenda.cs`: Google Calendar por su dirección secreta iCal. Se copia y se marca "Mi calendario" en el clic derecho; queda en `HKCU\Software\Notch`, nunca en el repo ni en una issue. Es de solo lectura. El almacén de citas de Windows está vacío en el portátil, por eso no se usa.
- Las citas salen en el panel (4) y en azul en el mes, y la isla avisa 15 minutos antes. En la barra no hay sitio fijo para la próxima.
- Probado en vivo: calendario (con los festivos públicos de Google), tiempo, descargas y Bloq Mayús. Lo demás, en la issue de pruebas.

## Equipo e iconos en los avisos (v0.13.0)

- Dos anillos a la izquierda de la bandeja: procesador (azul) y memoria (verde). Solo se repintan si algo cambia un 5 %. Si no caben junto a la música, se quitan ellos.
- Panel (`Equipo.cs`): procesador, memoria, disco y los 5 programas que más memoria usan, sumando sus procesos. La lista solo se lee con el panel abierto y no se mueve con el ratón encima.
- El porcentaje del procesador puede no coincidir con el del Administrador de tareas, que cuenta también la velocidad a la que va.
- Cerrar un programa: X, "Cerrar" para confirmar (como la X de sus ventanas) y, si a los 5 s sigue abierto, "Forzar". No se ofrece para lo de Windows, los protegidos, Notch ni WebView2, que lo usan otros programas por dentro.
- Cada notificación lleva el icono de su programa. Si no está en `AppsFolder`, se usa el logo que da Windows con la notificación; si tampoco, una campana. Las que llegan del móvil por Enlace Móvil están sin probar.

## Opciones de los paneles (v0.12.0)

- Batería: modo de energía (`Energia`, funciones de `powrprof.dll` que Windows no publica) y "Ahorrar siempre con batería", que pone al 100 % el umbral del ahorro automático y al quitarlo devuelve el que había (guardado en `HKCU\Software\Notch`). Enchufado, ese umbral no enciende el ahorro: comprobado.
- Sonido: silenciar el micrófono predeterminado.
- Luz nocturna, no molestar y volumen por aplicación solo abren su ajuste: Windows no da forma oficial de cambiarlos.
- El icono del programa que suena sale en la esquina de la carátula. Pulsar la carátula del panel abre ese programa, no la pestaña concreta.
