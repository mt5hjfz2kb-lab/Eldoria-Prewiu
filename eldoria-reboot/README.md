# Eldoria — Juego jugable (prototipo, no captura Unity)

Juego real en canvas móvil vertical, no fondo con marcadores: ciudad isométrica viva construida con sprites detallados del propio proyecto (Bastión sol/reloj protagonista, Cuartel, Aserradero, Granero, Cantera bloqueada hasta Bastión V, casas de oficio, lonja, pozo, carro, muralla, pinos), suelo urbano continuo con calles y plaza, río animado con puente, trabajadores y guardias caminando por rutas, humo de chimeneas, pájaros, brasas y luz de atardecer.

## Cómo se juega
Abrir `index.html`. Arrastra para mover la cámara (con inercia), pellizca o usa la rueda para zoom, toca edificios para seleccionarlos (anillo, zoom, panel). Entrena arqueros en el Cuartel con cola/progreso y coste de recursos, recolecta en Aserradero/Granero, mejora el Bastión. Botón MUNDO: mapa jugable con Valoria, bosque, huertos, ruinas, Corruptos y La Brecha; envía marchas que viajan, recolectan o combaten con flechas, barra de vida, daño flotante y recompensa, y vuelven a la ciudad. Objetivo Capítulo I encadenado, HUD premium flotante con iconos, sonido WebAudio (botón Sonido) y guardado en localStorage.

## Técnica y paso a Unity
2.5D pictórico con cámara controlada en Unity (sin cambio de motor). Se importa: sprites de edificios/iconos, jerarquía HUD, estados de selección, rutas de NPC/marcha, nodos y flujo del minuto. Se reconstruye en Unity: suelo urbano como malla/shader, sombras de contacto y luz URP, partículas (humo/agua/brasas), animaciones, audio con clips, enlace a sistemas/progresión/guardado reales. Validación al volver el PC: antes/después misma partida y resolución, legibilidad, rendimiento, controles y guardado.

## Verificación
`node --check game.js` y simulación headless del bucle completo: tocar Cuartel → entrenar (tropas 12→17) → Mundo → marcha a La Brecha → combate ganado → recompensa → marcha de vuelta → guardado. Sin navegador en este entorno, no hay captura del canvas; `preview-layout.png` es solo comprobación de composición con los sprites reales.

## Límites
Prototipo jugable de sensación y flujo, no el juego Unity real: sistemas simplificados. Assets binarios en `assets/` (sprites del proyecto, optimizados en `assets/game/*.webp`); a la rama `reboot/minuto-premium` sube el texto (`index.html`, `game.js`, este README) porque la vía de subida solo admite UTF-8. Sin fusionar a main, sin publicar, sin herramientas de pago.
