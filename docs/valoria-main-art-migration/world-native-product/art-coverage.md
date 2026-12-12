# Comprobaciones de sustitución artística

| Punto de presentación de Main | Sustitución y comprobación |
| --- | --- |
| Ciudad | Las tres superficies de caminos, distrito y puente mantienen sus renderizadores y materiales compartidos. El shader y el generador usan las mismas pinturas. |
| Terreno y caducifolios del mundo | Cuatro pinturas del terreno y tres del follaje entran por los materiales de las mallas existentes. Se cotejaron las dos escalas de los 2.482 emplazamientos caducifolios. |
| Brecha regional | Se sustituyó la pintura de la Brecha dentro de la textura existente. Los once segmentos coinciden con Main. Se comprobó la distancia al eje de cada píxel con alfa superior a 190. |
| Relieve regional | La luminancia del donante se consulta en los vértices del terreno. Se comparó con sus 410.856 píxeles de referencia sin desplazar los vértices. |
| Atalayas y cantera | El atlas conserva el dibujo de Ruin visible en la atalaya y la cantera compartida. Crag se aplica en las 162 rocas activas del terreno; catorce piedras de orilla conservan el pigmento de ribera. |
| Fisura | Una superficie de dos triángulos reemplaza físicamente las mallas y los siete materiales anteriores. Las cajas técnicas originales conservan el encuadre de los quince tramos abiertos y las doce cicatrices. |
| Lobos y Acechador | Los cuatro pelajes usan las mismas geometrías, jerarquía y doce animaciones. |
| Crestas, márgenes y agua | Se adaptó el color de las primitivas existentes y se retiraron los dos pigmentos anteriores del agua. Los 361 accesores originales conservan sus bytes. La huella de índices, posiciones y normales de BLD_Terrain está en el recibo. |
| Reserva de carne | HunterCache reemplaza los dos jabalíes visuales del recurso. Sus dos soportes técnicos conservan los límites que consulta la cámara. El punto táctil y las acciones de recolección permanecen en el mismo controlador. |

[Resultados y límites de las comprobaciones de activos](art-static-checks.json). [Capturas de referencia de los 105 estados de Main](reference-states.json). Cada registro distingue la correspondencia del donante, la referencia contextual y la falta de evidencia.

Los resultados estáticos de activos, la comparación de píxeles y las pruebas de control del verificador de partidas corresponden a las herramientas indicadas. Las capturas y medidas del jugador final, el recorrido completo y el dispositivo físico requieren recibos independientes.
