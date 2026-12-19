# Eldoria — Minuto premium v2 (prototipo jugable, no captura Unity)

Rehecho tras rechazo de la v1: arte nuevo generado para este prototipo, ciudad densa al atardecer con Bastión sol/reloj protagonista, distritos, plaza con fuente, mercado, patio de cuartel, río y puente, Brecha violeta lejana; mundo jugable con Valoria, bosque, ruinas y La Brecha con cristales.

Abrir `index.html` (móvil vertical). Flujo: Bastión I → edificios usables `!`/✓ y Cantera 🔒 → tocar Cuartel (zoom de cámara, anillo de selección, panel) → Entrenar arqueros (progreso, sonido WebAudio, objetivo avanza) → Salir al Mundo (transición de cámara) → tocar La Brecha → marcha animada hasta ella. Arrastra para mover la cámara; partículas de brasas y chispas violetas; HUD flotante con iconos ilustrados, recursos, objetivo Capítulo I y navegación Héroes/Ejército/Misiones/Inventario/Mundo-Ciudad.

## Técnica y paso a Unity
2.5D pictórico con cámara controlada en Unity (sin cambio de motor). Se importa: arte de ciudad/mundo como referencia y capas, iconos, jerarquía HUD, estados, vuelo ciudad→mundo, nodos y marcha. Se reconstruye en Unity: suelo urbano continuo y edificios como sprites con sombras de contacto, humo/agua/partículas reales, trabajadores, audio con clips, enlace a sistemas/progresión/guardado. Validación al volver el PC: antes/después misma partida y resolución, legibilidad, rendimiento, controles y guardado.

## Límites
Prototipo de sensación, no el juego real ni captura Unity: sin sistemas ni guardado. Assets binarios locales en `assets/`; a la rama sube el texto porque la vía de subida solo admite UTF-8.
