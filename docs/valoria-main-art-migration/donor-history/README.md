# Referencia histórica del donante · Región y pantallas

Las observaciones proceden del juego ejecutado en Unity y Chromium sobre `91b8de9874aed87219d733efa6e8e0aa56207f1e`. Este commit precede al donante fijado `6057c2604de84ae27f47ede44eafa294c96bcd24` por dos cambios urbanos. Las puntuaciones corresponden a la imagen histórica identificada en cada fila.

| Verificación | Resultado |
|---|---|
| Identidad de las fuentes | Ambos commits tienen el mismo subárbol `Unity/Assets/Eldoria`, `03de400f1a48fe3af5315529b130f50159c3dc5b`. Los árboles completos `Unity` son, respectivamente, `f40c30514700a668b8235a3d365299dce9a66645` y `43148a7f9a859d591f214e485cb4e298f8b453da`. Las 14 diferencias incluyen 13 rutas de la ciudad experimental y un documento. Cambian el aserradero, materiales de suelo, tres ilustraciones urbanas, `Modular25DWorld` y `ValoriaUrbanPlan`. |
| Región | En cada PNG del archivo de región se verificaron el hash registrado y la indicación de cámara Unity real. La prueba `CoronaRegionRendersAndRetainsGeographicRoutes` pasó en las dos fases, con 9 y 136 capturas respectivamente. La escena cargada pertenece a Eldoria. Las fases produjeron la misma cuadrícula `ce18c0d100b909915f30854fe34b820ec00b75a4bb52908b4d1c2cb151f1ca2a` y rutas `b9f2e5ffed15deabbc3d3f96632686591cd6eef73b1df3f05f7f55da7be98321`. Esta comparación es interna al donante histórico. |
| Salas | Chromium 158.0.8127.36, DPR 1, 390 × 844 y 844 × 390. El registro contiene 128 eventos, llegada a ocho salas en cada orientación, salida disponible en horizontal, 50 PNG y un vídeo. `Modular25DInterface.Rooms` instancia el prefab del HUD y abre los presentadores de Eldoria. El prefab, el instalador de salas y esos presentadores coinciden en las dos revisiones. El contenido visible alrededor de la ventana puede mostrar la ciudad anterior. |
| Límites | El job Unity y el recorrido DPR 1 pasaron. En ese mismo workflow falló el recorrido DPR 3 y se omitieron WebKit y el empaquetado posterior. El registro DPR 1 contiene una respuesta 404 sin identificar el recurso. Las imágenes de nombre, tutorial, construcción, HUD y Tesoros con suelo de fondo corresponden a la ciudad histórica. La referencia posterior de ciudad con el aserradero y las fachadas actuales requiere su propia captura. |

[Comparación de los dos commits](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/compare/91b8de9874aed87219d733efa6e8e0aa56207f1e...6057c2604de84ae27f47ede44eafa294c96bcd24) · [Jobs del recorrido](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/45802472999) · [Rutas, dimensiones y SHA-256 de los 195 PNG examinados](frames.tsv)

| Archivo original | SHA-256 comprobado del ZIP |
|---|---|
| [Cámaras y rutas · 15110501320](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/45802472999/artifacts/15110501320) | `30f4cc182c49529e699e452b04acc1c71a01ecec24d53b46ac48ac4354ae7379` |
| [Recorrido WebGL DPR 1 · 15114526641](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/45802472999/artifacts/15114526641) | `ff1a9580584f87134bf4bf009083dbbe824f2878aa959604d4c967a5dde8db22` |
| [Comparativa entre dos versiones experimentales · 15114281960](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/45802472999/artifacts/15114281960) | `6597cbf11b41fb6b54138da57bfaace4ec16b0e4c8180a989fa85f4b2f57d384` |

## Evaluación visual

Se inspeccionaron los ocho pares de salas en retrato y paisaje, los estados de nombre, construcción y recompensa y las vistas de región. Cada nota pondera la presencia y el encaje del arte en el fotograma mostrado. En interfaz, «Espacio» mide el encaje de marcos, ilustraciones y capas. En región mide contacto con el terreno, profundidad y continuidad. La legibilidad se juzgó sobre las resoluciones capturadas. La comprobación de visibilidad y respuesta en el teléfono físico sigue pendiente.

| Pantalla o estado | Recursos /20 | Espacio /20 | Coherencia /15 | Composición /15 | Luz y material /10 | Lectura /10 | Pulido /10 | Total /100 | Observación en las imágenes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| Entrenamiento | 17 | 16 | 12 | 12 | 8 | 7 | 7 | 79 | Arquera y patio comparten luz cálida y suelo. El cartel T1 se superpone a la diana. En paisaje la orden conserva una gran superficie vacía bajo el coste. |
| Salón de héroes | 17 | 13 | 12 | 12 | 8 | 6 | 6 | 74 | Aldric y Lyra se reconocen por silueta y color. En paisaje quedan los retratos recortados y los candados ganan peso. En vertical el fondo rectangular de selección sobresale del botón central. |
| Tesoros diarios | 15 | 12 | 12 | 11 | 8 | 5 | 6 | 69 | Cofre y recompensas destacan en vertical. En horizontal la ventana ocupa una fracción pequeña de la altura, comprime el calendario y deja a la vista la ciudad anterior. |
| Buzón de informes | 14 | 13 | 10 | 12 | 6 | 7 | 6 | 68 | Las ilustraciones de criatura ayudan a distinguir filas. Las pestañas rojas y doradas, el pie marrón y las tarjetas grises tienen pesos distintos. El tamaño de los sellos compite con los títulos. |
| Preparación de marchas | 15 | 12 | 11 | 11 | 7 | 7 | 6 | 69 | El retrato de Aldric domina. Los dos huecos de héroe, las zonas vacías alrededor de las cantidades y la botonera muy alargada en horizontal restan unidad. |
| Vigilantes | 18 | 16 | 13 | 13 | 9 | 7 | 8 | 84 | El camino ilumina y conecta los hitos con el castillo. La ficha inferior mantiene legible el combate; las cifras de la ruta se pierden sobre los claros de ladera. |
| Exploradores | 18 | 16 | 13 | 13 | 9 | 8 | 8 | 85 | Mesa, pergamino y paisaje comparten perspectiva. Las expediciones se distinguen por su ilustración y medalla. En paisaje la fila de tarjetas tapa casi toda la escena de la mesa. |
| Mochila | 14 | 12 | 11 | 10 | 7 | 5 | 5 | 64 | Los paquetes se distinguen por material y silueta. La repetición de indicadores rojos domina las tarjetas. En paisaje cantidades, paginación y botones ocupan una zona central muy pequeña. |
| Introducción de nombre | 16 | 14 | 12 | 12 | 8 | 8 | 7 | 77 | El portal de piedra enmarca el panel. El texto, el campo y la acción se leen en el centro; tras el portal se ven la franja de recursos y la zona inferior del HUD. |
| Ventana de construcción del aserradero | 15 | 14 | 12 | 12 | 8 | 7 | 7 | 75 | El dibujo del edificio y la madera preparan la acción inferior. El sello de cierre y la mano están muy próximos al borde. El edificio y el suelo que rodean la ventana son de la revisión histórica. |
| Tutorial y temporizador de obra | 14 | 12 | 11 | 11 | 7 | 6 | 6 | 67 | La mano separa la llamada a construir del terreno y el contador queda junto a la obra. A escala de ciudad, rótulo y temporizador tienen pocos píxeles y compiten con los edificios. |
| HUD urbano con correo y mundo | 15 | 14 | 12 | 12 | 8 | 7 | 7 | 75 | Los medallones inferiores y la barra estrecha dejan la ciudad visible. Las etiquetas pequeñas del aserradero y Bastión se acercan a los cuerpos de las fachadas en el encuadre de nivel V. |
| Recibo de recompensa | 14 | 12 | 11 | 11 | 7 | 7 | 6 | 68 | La tarjeta central y el botón contrastan con el fondo oscurecido. Hay gran separación entre el botín y la confirmación; el icono ocupa poco espacio. Esta observación solo cubre el recibo fijo de madera. |
| Región cercana, bosque y ribera | 16 | 14 | 12 | 11 | 7 | 7 | 6 | 73 | Castillo, aserradero y cantera se distinguen por silueta. Caminos y riberas son continuos. Las sombras de contacto son discretas y el grano de hierba se repite alrededor de edificios grandes. |
| Región media y Brecha | 15 | 13 | 12 | 11 | 7 | 6 | 6 | 70 | El río y la fisura violeta permiten orientarse. Las masas de árboles y piedras pierden separación al alejar la cámara y algunos tramos de camino apenas se leen. |
| Región panorámica | 13 | 12 | 11 | 10 | 6 | 5 | 6 | 63 | Costa, río y Brecha siguen siendo reconocibles. La baja definición del terreno se aprecia en manchas de color, y poblaciones y nodos tienen poco contraste a esta escala. |

[Salas](rooms.jpg) · [Ventanas, reloj y recibo](ventanas.jpg) · [Región y Brecha](region.jpg)

## Comparación pendiente

Para cada fila se necesita el estado homólogo de Main y el de la candidata exacta, con la misma progresión, orientación y encuadre de la cámara funcional cuando exista. El rótulo del archivo histórico aísla la revisión utilizada en cada comparación. La referencia histórica no acredita la reconstrucción actual del aserradero ni de Bastión V. Para una ventana con escenario visible se evaluarán por separado su interior y el fondo de la versión correspondiente.

El archivo de recorrido no incluye fichas de héroe individuales, lecturas de correo, contenido de informes abiertos, todas las rarezas ni todas las confirmaciones. Esos estados siguen pendientes de valoración independiente. Ninguna puntuación de la tabla cuantifica la mejora de la candidata ni concede su aprobación artística o funcional.
