# Notch

Parte derecha de la barra de tareas para Windows 11. WPF en C# 5, compilado con el `csc.exe` de .NET Framework (sin SDK).

## Estado (15 dic 2026, v0.5.0)

- Pasó de ser un notch arriba a ir en la barra de tareas, porque arriba tapaba las pestañas. El notch de arriba es la versión 0.4.0 del historial.
- Funciona en el portátil.
- Sin probar en el sobremesa (sin batería y quizá con otra resolución).
- Pendientes en las issues.

## Cómo va

- `Barra.Leer` busca los huecos con UI Automation. Si una actualización de Windows cambia los nombres, devuelve null y se queda la barra de Windows.
- La flecha de iconos ocultos y los iconos de otros programas son los de Windows: no se tapan.
- Al cambiar de canción, Brave se queda sin sesión de medios 1-2 s: `SinMusica` espera 5 s antes de darla por acabada.
- Para ver un panel sin ratón: `Notch.exe --ver musica|sistema` (con el otro cerrado antes).
- Las notificaciones son privadas: no capturarlas ni registrarlas al probar.
