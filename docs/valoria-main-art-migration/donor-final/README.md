# Valoria Experimental · referencia exacta de donación

El paquete privado corresponde al donante `6057c2604de84ae27f47ede44eafa294c96bcd24`. La solicitud de captura se ejecutó desde `cbbbc75092912636e11807f5469ab23a9c97b45d`, intento 1 del run 46200165138. El ZIP tiene 164 688 081 bytes y SHA-256 `ae5fb99202b747442aa80fc9e2ac148e4b010bfbc4cb91af8ff629e8b4742605`. Se comprobaron su CRC, las referencias Git de los manifiestos y la huella del ejecutor. El manifiesto WebGL enlaza al manifiesto nativo mediante `3857290b452725ec2f5adfc3486247af6396e2b2fad76159ed84c85748fadad3`.

[Run exacto](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46200165138) · [Artefacto 15287220084](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46200165138/artifacts/15287220084) · [Integridad de cada fichero](integridad.tsv)

## Cobertura ejecutada

| Medida | Evidencia |
|---|---|
| Unity 6000.3.23f1 | Nueve casos EditMode pasaron. La misma prueba PlayMode de Región pasó en dos ejecuciones, con 9 y 136 renders de cámara. Se verificó cada fichero frente al SHA-256 y las dimensiones anotadas. Las fases before/after son internas al donante. |
| Geografía | Los bytes de cuadrícula y rutas coinciden entre ambas fases y ambas revisiones experimentales. SHA-256 de la cuadrícula `ce18c0d100b909915f30854fe34b820ec00b75a4bb52908b4d1c2cb151f1ca2a`. Rutas `b9f2e5ffed15deabbc3d3f96632686591cd6eef73b1df3f05f7f55da7be98321`. Falta cotejar Main y candidata. |
| WebGL | Chromium 141.0.7390.37, Playwright 1.56.0, DPR 1, 390 × 844 y 844 × 390. El recorrido llega a Bastión V y entra en ocho salas por orientación. Hay 52 PNG y 128 eventos. La ceremonia de Tesoros se capturó. El diario registra una respuesta 404 cuyo recurso queda sin identificar. |
| Vídeo | WebM de recorrido con SHA-256 `3188ab96ef0e2fc4697dba3335e8067df88a1593e40eb86b0f418fc10acacbab`. Diario `b28da5aa8c5249ebb80ae28356c725f0594109a7aa04ecf24da6e0b52c3329d4`. |
| Compilación privada | El manifiesto identifica siete ficheros del reproductor mediante hashes. El ZIP contiene las evidencias de ejecución. Los binarios completos para reinstalación requieren un paquete separado. |
| Plataformas y obligaciones pendientes | El paquete cubre las plataformas indicadas arriba. Las pruebas en WebKit, Android e iPhone físico, la paridad con Main, las métricas de rendimiento y la inspección de representaciones residentes de la candidata requieren evidencias propias. |

[Todos los fotogramas](fotogramas.tsv) · [Casos NUnit y hashes XML](pruebas.tsv) · [Región](region.jpg) · [Ciudad y ventanas](ciudad-y-ventanas.jpg)

| Centros de interacción observados en Bastión V | Vertical | Horizontal |
|---|---:|---:|
| Entrenamiento | 6 | 7 |
| Salón de héroes | 6 | 6 |
| Tesoros | 2 | 2 |
| Buzón | 11 | 10 |
| Preparación de marchas | 7 | 7 |
| Vigilantes | 5 | 5 |
| Exploradores | 7 | 7 |
| Mochila | 27 | 27 |
| **Total** | **71** | **71** |

Se comprobaron las huellas de los 16 registros y las 142 coordenadas centrales. Todas quedan dentro de su viewport. La lista identifica qué encontró la sonda por orientación. Para cerrar el contrato de Main se requieren también los rectángulos funcionales, acciones, estados, destinos y reglas de visibilidad del control correspondiente en Main y candidata.

[Centros, coordenadas y nombres](controles.tsv) · [Salas en vertical](salas-vertical.jpg) · [Salas en horizontal](salas-horizontal.jpg)

## Diferencias con el histórico

La referencia histórica se ejecutó en `91b8de9874aed87219d733efa6e8e0aa56207f1e`, con Chromium 158.0.8127.36 para DPR 1. El nuevo paquete aporta dos capturas explícitas, Actividades y Consejo, y referencias de ciudad y ventanas respaldadas por el commit exacto. Los PNG coincidentes en nombre y tamaño se compararon tras decodificar RGB, canal a canal. Se mantuvieron fijos los nombres de los estados. El reloj de ejecución, los datos mostrados y la versión de Chromium pueden diferir.

- En Región fueron idénticos 6/9 fotogramas de la primera fase y 1/136 de la segunda. La cuadrícula y las rutas sí permanecen idénticas a nivel de bytes.
- Entre los 50 PNG WebGL homólogos, todos tienen al menos un píxel diferente. En la vista panorámica de Bastión V el 5,3594 % de píxeles varía más de ocho niveles en algún canal. En el segundo encuadre del recorrido de Bastión V asciende al 11,2480 %.
- Exploradores cambia de selección visible de encargos. La toma histórica muestra Rastros de la Brecha, Patrulla corrupta y Viajeros perdidos. La exacta muestra Patrulla corrupta, Viajeros perdidos y Suministros extraviados. El cambio supera ocho niveles en un 19,4121 % de píxeles en horizontal y un 5,1802 % en vertical. Las dos filas incorporan tres tarjetas. La diferencia de contenido impide atribuir ese porcentaje al arte.
- El recibo de recompensa y las ventanas con ciudad visible ya disponen de fondo registrado en el donante exacto. Las capturas permiten inspeccionar el resultado compuesto. Para determinar residencia de texturas, sobrecarga o capas ocultas hace falta instrumentación adicional de la candidata.

[Run histórico](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/45802472999) · [Comparación RGB por imagen](fotogramas.tsv) · [Evaluación de los estados observados](evaluacion.md)
