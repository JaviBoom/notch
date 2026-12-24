# Notch

Barra de tareas propia para Windows 11, puesta encima de la de verdad. WPF en C# 5, compilado con el `csc.exe` de .NET Framework (sin SDK).

## Estado (24 dic 2026, v0.23.0)

- v0.23.0 (24 dic), para que la use cualquiera:
  - Ajustes (`Ajustes.cs`, `Ajustes.xaml`): ventana normal, que sí coge el teclado. Sale la primera vez, con el clic derecho y al abrir `Notch.exe` con él ya puesto (evento `NotchAjustes`). Sustituye a las opciones del clic derecho y a `--ciudad` e `--idioma`. Las casillas usan `Checked`/`Unchecked` y no `Click`, que no llega con un lector de pantalla.
  - Si pasan 30 s sin poder ponerse (barra que se esconde sola o no reconocida), lo cuenta y ofrece cerrarse.
  - Fallo grave arreglado: si `Tic` lanzaba una excepción, WPF no volvía a poner en marcha el `DispatcherTimer` y la barra se quedaba parada para siempre. Comprobado provocándolo. Quien añada otro temporizador, que capture dentro.
  - Aviso de versiones nuevas (`MirarVersion`), apagado de serie. Probado con una copia que se creía la 0.1.0.
  - Iconos propios: los de los Ajustes y el logo salen de `iconos/render.py` (Blender); `notch.ico` se saca de `logo.png` a 512. Los demás son trazos en `Aero.cs` (`trazos`), por la letra de Segoe a la que sustituyen: los usan la barra y los avisos en el estilo normal, y los botones en los dos (`Plantilla`). Una letra sin trazo sale como letra.
  - Bluetooth (`Bluetooth.cs`): icono a la izquierda de la red con su panel. Solo sale si el PC tiene y cabe dejando 3 puntos a cada lado de cada icono; atenuado si está apagado. En el sobremesa cabe porque no hay batería, y de paso llena el hueco que quedaba junto a los iconos ocultos. Sin Bluetooth, `Apretar` separa los iconos hasta 8 puntos. Visto apagado; encendido y con aparatos conectados, sin probar.
  - Recordatorios: suenan a su hora también a pantalla completa o sin sitio en la barra, y salen escritos en cuanto se puede. Probado simulando la pantalla completa.
  - Calendario: `TZID` se traduce con la tabla de Windows (`icu.dll`). Las citas que se repiten se cuentan en su zona y luego se pasan a la del PC. Probado con una de Tokio inventada.
  - Publicar: cambiar `AssemblyVersion`, pasar a `main` y subir la etiqueta `vX.Y.Z`. GitHub compila, hace el zip y crea la versión. Probado con la v0.23.0.
  - Para probar sin cerrar la barra puesta: una copia con otro `Mutex`, otro evento, otra clave de registro y otra `CarpetaMesa`. La clave Run es la misma: no tocar ahí «Abrir al encender el PC».

- Dónde se quedó (24 dic por la noche): v0.23.0 publicada y en `main`. La rama `brillo-monitor` está subida, probada y puesta en el sobremesa, sin fusionar ni publicar; el número de versión sigue en 0.23.0. En el portátil falta poner la v0.23.0.
- Lo siguiente, por orden:
  1. Por qué crece la memoria (issue #6): 97 a 132 MB en 40 minutos, y es memoria nativa, no de .NET. Empezar por ahí.
  2. Fusionar `brillo-monitor`, subir `AssemblyVersion` y publicar.
  3. Que Javier mire: un juego de verdad a pantalla completa, y el Bluetooth encendido con aparatos conectados.
- Brillo de monitores externos (rama `brillo-monitor`): por el cable (DDC/CI, `Pantalla.Monitor`), solo el monitor principal y si lo tiene activado. Probado con el LG del sobremesa. Sin batería, el brillo, «No apagar la pantalla» y la luz nocturna salen en el panel del equipo (`PantallaAlEquipo`).
- Las notas de cada versión se escriben a mano después de publicar (`gh release edit`): la automática solo pone el SHA-256.

- Pasó de ser un notch arriba a ir en la barra de tareas, porque arriba tapaba las pestañas. El notch de arriba es la versión 0.4.0 del historial.
- Funciona en el portátil.
- Funciona en el sobremesa (sin batería, 2560x1080), desde el 24 dic.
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
- v0.19.0 (22 dic): iconos con detalle en el estilo Aero y la previsión de la semana en el panel del calendario (misma petición a Open-Meteo de antes, con 7 días). Los dibujos son vectores en `Aero.xaml`; la clave es la letra de Segoe Fluent Icons o el botón de Windows al que sustituyen. Los del tiempo salen en los dos estilos. También aleatorio y repetir en el panel de música (solo si el reproductor los permite; probados con uno de prueba) y «Avisar al llegar al 80 %» en el de batería, apagado de serie (`Avisar80`). En la Mesa, copiar un color de la pantalla (`ElegirColor`): una ventana casi invisible recoge el clic y se quita antes de mirar el píxel; probado que da el color exacto y que el clic no pasa abajo.
- La idea de Javier es que la use más gente: cada cosa nueva se prueba también sin nada configurado (una copia con otra clave de registro) y con el estilo normal, no solo con Aero.
- v0.21.0 (23 dic). Gasto igual que la v0.20.1, medido con las dos: 1,6-3 % de un núcleo en reposo y 8-11 % moviendo el ratón sin parar por los iconos:
  - Botón central en un icono: cierra la última ventana usada (`CierraCentral`, apagado de serie). Windows ya usa ese clic para abrir otra ventana, así que hace falta un gancho del ratón para quitárselo; solo está puesto con el ratón encima de la barra. Se cierra al soltar, y solo si se suelta en el mismo icono. Si no se sabe qué ventana es, el clic pasa a Windows.
  - Doble clic en el hueco: enseña el escritorio. Los dos necesitan los iconos propios puestos.
  - `OtroReproductor`: el elegido a mano manda hasta que se cierra o lleva un minuto parado mientras suena otro. Probado con dos reproductores falsos.
  - VPN en el panel de red (`EsVpn`): por el nombre del adaptador. Sin probar con una de verdad.
  - Avisos del gasto de Claude al 90 % y al renovarse (`AvisarLimite`). Probados con un archivo inventado.
- Inglés (v0.22.0, 23 dic): `Idioma` y `Textos.cs`. El código y `Notch.xaml` siguen en español, y ese texto es la clave. Todo lo que se vea va con `Idioma.Tr("...")` y su línea en `Textos.cs`; si falta, sale en español. Los textos con partes se traducen a trozos, así que hay que pensar el orden en inglés. Manda el idioma de Windows, o el de los Ajustes. Los paneles, vistos en inglés en el portátil; en un Windows en inglés, sin probar.
- Sin permiso para las notificaciones, el panel enseña un botón que lo pide o abre el ajuste (`PedirPermiso`). Sin probar en un PC que no lo tenga dado.
- `.github/workflows/compilar.yml` compila y pasa la prueba en GitHub con cada subida. Al sacar versión hay que cambiar también `AssemblyVersion` en `Notch.cs`.
- Icono de red cortado junto a la flecha de ocultos (v0.20.1): la parte derecha mide lo que deja Windows y lo nuestro ocupaba más. `Apretar` junta los iconos lo justo, hasta 10 puntos por zona. Probado quitándole 16 puntos de sitio; con el icono del wifi, sin ver (mide lo mismo que el del cable).
- El medidor de sonido se queda abierto hasta que cambia la salida: abrirlo cada vez costaba 1,7 ms, diez veces por segundo; ahora 0,05.
- Aero suave (v0.20.0, 22 dic, decisión de Javier): el azul y verde no le convencía. Ahora los paneles y avisos llevan el negro de siempre con un reflejo poco visible, y los iconos van a medio camino entre minimalista y Frutiger: sin contorno oscuro y con degradados casi planos.
- Estilo Frutiger Aero (v0.18.0, 22 dic, idea de Javier): opción de los Ajustes, apagada de serie (`HKCU\Software\Notch\Aero`). En `Aero.cs` y `Aero.xaml`: pinceles que sustituyen a los de `Notch.xaml`. Solo degradados fijos, para no gastar más. Al cambiarlo se reinicia la barra.
- Auditoría del 22 dic (v0.17.1): `Win32.Colores` tarda un fotograma en contestar, así que siempre en otro hilo (paraba la interfaz unos 30 ms cada 5 s y 15 al cambiar de ventana). Enchufado, sin música: de 1,64 a 1,17 % de un núcleo. Las notificaciones solo se leen enteras si cambian. Un recordatorio no lo tapa otro aviso.
- Letra en la barra (v0.17.0): apagada de serie, porque entonces se pregunta por cada canción. Ancho fijo mientras hay letra. Probada con una canción de verdad el 22 dic: el título arriba y el verso debajo, en el sitio del artista (así lo quiere Javier), y nada se mueve. En el portátil está encendida.
- Atajo del micrófono (v0.20.0): Ctrl+Alt+M con `RegisterHotKey`, apagado de serie (`AtajoMicro`, en los Ajustes). A pantalla completa no hay aviso: pita grave al silenciar y agudo al activar (el pitido, sin probar).
- Cambiar Windows entre claro y oscuro desde la barra: probado y descartado. Con el color de énfasis puesto, la barra de Windows no cambia y queda a medias.
- Salud de la batería (v0.19.0): `powercfg /batteryreport`, una vez, al abrir su panel; el informe se borra enseguida. WMI no da la capacidad de fábrica en el portátil.
- Cronómetro (v0.19.0): tercera opción del temporizador, al pulsar su texto. Por dentro es un tramo de 12 horas contado al revés, así que apunta los minutos igual. Si el PC se suspende, ese rato cuenta.
- En la barra no cabe nada más junto a la hora: un dibujo del tiempo ahí se comía el icono de la red.
- Temporizador: en la tira solo cabe la cuenta atrás, sin texto. Se pierde si se cierra Notch, pero no si se reinicia solo. A pantalla completa suena y el aviso sale al volver.
- Gasto (15 dic, de un núcleo): sin cable y con música, 1,4-2 % en reposo, con picos del 6-9 % al cambiar mucho de ventana; con cable y música, 2-4 %. El 0,2 % que ponía aquí no se ha vuelto a ver sin cable. Lo caro es repintar: los paneles van en otra ventana, las barritas cambian a saltos sin animación y el brillo de la pila es una pasada suelta cada 8 s. Una animación que no termina obliga a repintar aunque no se mueva nada.

- `Iconos.cs` pinta los iconos de la izquierda encima de los de Windows y deja pasar los clics: abrir, anclar, arrastrar y las miniaturas los lleva la barra de verdad. Si no consigue un icono, deja el hueco transparente. Se quita en los Ajustes.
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
- Para ver un panel sin ratón: `Notch.exe --ver musica|bluetooth|red|sonido|bateria|calendario|avisos|equipo|claude` (con el otro cerrado antes).
- Las animaciones continuas (barritas con `Audio.Nivel`, brillo de la batería) solo van con el cargador puesto. Sin él las barritas desaparecen y la pila queda fija. Es decisión de Javier.
- Batería: pila tumbada con el número dentro. Antes fue el icono de Windows y luego una bola de líquido, y ninguna le gustó.
- Arranca con Windows desde el 15 dic en el portátil (clave Run del registro, se cambia en los Ajustes).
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

## Mesa, GitHub y volumen por aplicación (v0.16.0)

- «Claude ha terminado»: `MirarClaude` lee cada 3 s el final de los registros de `~/.claude/projects` que hayan cambiado y busca la línea `turn_duration`. Solo avisa de turnos de más de un minuto. No toca la configuración de Claude Code. Ese formato no es oficial: si deja de avisar, mirar si ha cambiado.
- «Claude te necesita»: la barra lee `%LocalAppData%\Notch\claude.json`, que escribe un hook `Notification` de Claude Code. El hook NO está puesto: lo tiene que añadir Javier (la línea, en el README). Leyendo los registros no se distingue de un comando largo.
- `Mezclador.cs`: volumen de hasta 5 aplicaciones en el panel de sonido y velocidad de la red en el suyo (solo con el panel abierto). Botón central sobre la música: pausa.
- «Va a llover»: con la previsión por cuartos de hora de Open-Meteo, como mucho una vez cada 3 horas. Probado el cálculo; el aviso no se ha visto en vivo.
- `GitHub.cs`: estado de lo último subido en los 8 repositorios más recientes (incluye Vercel, que lo publica ahí). Con `gh`, cada 2 minutos enchufado, 5 con batería y 30 segundos si hay algo en marcha. Apagado de serie (`HKCU\Software\Notch\GitHub`); en el portátil está encendido.
- Panel de la hora: barras con lo estudiado de lunes a domingo, y el próximo examen (título con «examen» o «parcial») aunque no esté entre las cuatro próximas citas. Lo del examen solo está probado con datos inventados: falta poner el calendario.
- Saltar 10 y 30 segundos: probado con un vídeo. Disco casi lleno (menos de 10 GB): el aviso no se ha visto en vivo.
- Mesa (`Mesa.cs`): un solo icono para portapapeles (12, con 4 imágenes como mucho, solo en memoria), archivos dejados (rutas, no copias), notas y recordatorios, y texto de la pantalla (`OcrEngine`). Se quita en los Ajustes. El portapapeles se lee siempre en un hilo aparte: puede hacer esperar.
- Nuestras ventanas no cogen el teclado; al pulsar en «Apuntar» se activa la de los paneles y con Intro o Escape se devuelve a la que lo tenía.
- `Background` de las zonas es `#01FFFFFF`: con `Transparent`, el ratón y lo que se arrastra pasan a la barra de Windows.
- Probado en vivo: copiar texto e imagen, leer texto, escribir una nota, que salte un recordatorio y arrastrar hacia dentro y hacia fuera.
- Memoria: abierta 3 días llegó a 254 MB (recién abierta, 82). Repitiendo miles de veces cada lectura por separado, y la barra entera 10 veces más rápido, no se reproduce. Sin causa encontrada; los datos, en la issue de pruebas.

## Lo gastado de Claude (v0.15.0)

- Dos barritas junto a los anillos, 5 horas y semana, con lo gastado, igual que en la terminal (decisión de Javier). Naranja desde el 75 %, rojo desde el 90 %.
- No se pregunta a Anthropic ni se tocan credenciales: la barra de estado de Claude Code (`~/.claude/statusline.js`, en el repo de configuración) deja los límites en `~/.claude/limites.json` y `LeerLimites` mira cada 3 s si ha cambiado.
- Solo se actualiza al usar Claude Code en ese PC: lo gastado en la web o en el otro PC no sale hasta entonces. Pasada la hora de renovarse se pone a cero.
- Sin ese archivo no sale nada. Si la música se queda con menos de 200, se quita.

## Extras y calendario (v0.14.0)

- `Extras.cs`: punto de micrófono (naranja) y cámara (verde) sobre el altavoz, descargas, USB con "Expulsar" en el panel del equipo, no apagar la pantalla (2 horas, en el panel de batería), minutos estudiados, cascos con poca batería, Bloq Mayús, recortar la pantalla y el tiempo.
- La isla se puede pulsar solo cuando trae una acción (descarga y USB). Una descarga solo se abre de un clic si es un documento, imagen o similar; los programas se enseñan en su carpeta.
- USB: solo los que Windows da como extraíbles. Un disco duro externo no sale.
- El tiempo necesita ciudad (en los Ajustes; vacío la quita). Va a Open-Meteo con las coordenadas a un decimal.
- `Agenda.cs`: Google Calendar por su dirección secreta iCal. Se pega en los Ajustes; queda en `HKCU\Software\Notch`, nunca en el repo ni en una issue. Es de solo lectura. El almacén de citas de Windows está vacío en el portátil, por eso no se usa.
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
