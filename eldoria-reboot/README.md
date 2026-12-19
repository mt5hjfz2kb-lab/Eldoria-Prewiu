# Eldoria — Minuto premium (prototipo jugable, no captura Unity)

**Tipo:** prototipo exportable HTML/canvas móvil vertical (450×900). Abrir `index.html`.
**Flujo de 1 minuto:** Bastión I → edificios usables marcados con `!` (Cantera bloqueada 🔒) → tocar Cuartel (cámara se acerca, edificio reacciona, panel) → Entrenar (progreso + sonido) → Mundo (vuelo de cámara) → tocar La Brecha → marcha animada hasta La Brecha. Arrastra para mover la cámara de ciudad; navegación inferior Héroes/Ejército/Misiones/Inventario/Mundo-Ciudad.

## Técnica elegida
2.5D pictórico con cámara controlada (sprites pintados sobre suelo autorado, sombras de contacto, parallax suave). Es la vía que conserva los sistemas Unity y los assets ya creados; 3D estilizado completo costaría rehacer ciudad/mundo sin ganancia probada en móvil. No se propone otro motor: Unity sigue siendo el motor; este prototipo valida sensación, lectura y flujo antes de portar.

## Assets
Sprites e iconos propios del repositorio/workspace de Eldoria (Bastión/Cuartel/Granero/Aserradero/Cantera Ocaso-Main, pinos, región, set de iconos Ocaso). Sin assets de terceros ni de pago. Sonido: síntesis WebAudio en código (sin archivos).

## Qué se importa a Unity / qué se reconstruye
- Importa: sprites/iconos (ya están en el repo), paleta, jerarquía HUD sin marcos, estados `!`/🔒 sobre edificios, panel inferior de edificio, vuelo ciudad→mundo, nodos del mundo con ruta de marcha, feedback sonoro como referencia de diseño.
- Se reconstruye en Unity: escena Valoria con suelo urbano continuo y sombras de contacto reales, cámara con pan/zoom acotado y easing, animaciones de toque (escala/glow), partículas (humo, polvo, destellos Brecha), trabajadores, audio con clips propios, y enlace a los sistemas reales (entrenamiento, marcha, guardado) sin tocar reglas.

## Validación cuando vuelva Unity/PC
Misma partida y resolución antes/después (capturas A/B misma cámara/estado), legibilidad a tamaño móvil, rendimiento (fps/draw calls en dispositivo), controles táctiles (tap vs drag, zoom), y guardado/reapertura tras entrenar y marchar. Si el minuto no parece cambio de generación, corregir aquí antes de extender el estilo.

## Límites honestos
Prototipo de sensación, no el juego: sin sistemas reales, sin guardado, arte reutilizado tal cual, suelo/ciudad simplificados. No compilado en Unity (PC apagado). Rama separada, sin fusionar a main, sin publicar.
