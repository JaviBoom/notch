# Notch

Widget de música para Windows 11. WPF en C# 5, compilado con el `csc.exe` de .NET Framework (sin SDK).

## Estado (15 dic 2026, v0.3.1)

- Funciona en el portátil.
- En reposo es una raya con el progreso, porque la pastilla fija tapaba las pestañas y los botones de las ventanas.
- Al cambiar de canción, Brave se queda sin sesión de medios 1-2 s: `SinMusica` espera 5 s antes de darla por acabada.
- Estilo: Dynamic Island de Apple (negro, se funde con el borde, muelle al abrir, rojo para hoy, verde para la batería).
- Hora, batería y mes hechos. Los eventos del calendario, pendientes de decidir (issue #3).
- Para ver una vista sin ratón: `Notch.exe --ver musica|calendario|bateria` (con el notch cerrado antes).
