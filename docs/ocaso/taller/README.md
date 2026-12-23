# Eldoria · Valoria en miniatura

Candidata artística de Bastión I–V sobre Ocaso 457d11c40451997967d4ded351819a875ce6d359. El objetivo es que la silueta se lea en una pantalla pequeña. Usamos el método de las maquetas de Brickworld con arquitectura y emblemas propios de Eldoria. La ciudad mantiene sus cinco parcelas, la cámara, la progresión, los temporizadores y las reglas de construcción. En el mapa se conservan las coordenadas de la puerta, el relieve, el agua y los destinos. No cambia ninguna tabla, botón, ruta, coste ni formato de guardado.

## Autoría y revisión

Modelos originales hechos en Three.js, luz y oclusión precalculadas en C++17, exportados como texturas RGBA al tamaño de cada original. El catálogo y la galería de Eldoria se consultaron antes de modelar. Los GLB anteriores de talleres no aportaban una familia de cinco grados con esta proporción. Se conservaron las referencias y los materiales del juego. No se carga ningún GLB nuevo ni se recupera el modelo de Bastión archivado. El patio de entrenamiento es una ilustración original generada para este encargo en formato 2:3. Las superficies de interfaz se calculan con enamel.cjs. Se conservan las capas de parallax, las ilustraciones de personajes y los atlas con áreas interactivas.

La primera revisión de miniaturas mostró muy poca diferencia entre I y II. Se bajó la entrada de I y se reservaron la segunda torre posterior y la cubierta de la puerta para II. En V el remate de amatista permite reconocer la silueta desde lejos. Se corrigieron la oclusión de la carga de la cantera y los arbustos aislados de los primeros graneros. Los reflejos del emblema se registran en las cinco elipses proyectadas de la fachada. El nuevo tono del río y el contraste de la Brecha se deben evaluar en Unity. Los pases de iluminación comparten las máscaras de terreno existentes.

## Reproducción del lote

Desde esta carpeta con Node 22, ImageMagick 6 y g++.

```sh
npm install --ignore-scripts
g++ -std=c++17 -O3 -ffast-math forge.cpp -o forge
node bake.mjs list
node bake.mjs
node verify.cjs
```

El render se escribe en proofs, sin sustituir el proyecto. El índice assets.json contiene ruta, ángulo, suelo y tamaño. PROOF=360 reduce la resolución de inspección. Para regenerar los ocho elementos escalables en el proyecto se usa node enamel.cjs, que escribe en las rutas de CoronaBrecha. El verificador necesita el commit original disponible en Git. La ilustración de entrenamiento ya está incluida en su ruta de importación.

## Pruebas que quedan a cargo del reproductor

Comparar en los mismos encuadres con Ocaso. Comprobar perfil vertical y horizontal, las pulsaciones sobre obra y madera en 390 × 844, el cambio de grado de cada parcela con Bastión fijo, la transición al mundo, selección, marcha y regreso. Revisar la lectura de la misión, el tutorial, el nombre, diálogos, Consejo, Mochila, Héroes, Exploradores, Vigilantes y su combate, Marchas, Entrenamiento, Correo, Informes, Tesoros, menús y transiciones en guardados reales. Verificar persistencia de los recursos y de las colas. El control de recursos no acredita el resultado en el motor.
