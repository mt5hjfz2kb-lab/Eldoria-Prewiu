# Mundo 4X de la PR 201

El primer cambio aplica en origen los atlas existentes y los materiales del terreno y prepara las cinco bibliotecas de modelos que genera Unity 6000.3.23f1. El candidato mantiene los controladores de cámara, interacción, geografía, marchas y LOD de Main. `static-inputs.json` enumera preimágenes y dependencias compartidas. La retirada del original queda registrada en el segundo cambio, después de verificar el producto.

## Geometría y consultas

El delta Git en `tools/valoria-main-art-migration/world/landscape.patch` reconstruye 49.578.520 bytes en la ruta original de RegionOneBlenderWorld.glb. El preparador comprueba el Git blob de Main, el SHA-256 del parche y ambos hashes del resultado. Se conserva el importador original. El GLB final sustituye al original en el mismo archivo.

Los 462 Pilot_Pine y 5.047 BLD_ForestMass_ observados en la captura de referencia tienen los mismos extremos indexados, transformaciones, bounds tras el ajuste de LOD y condiciones de visibilidad en los dos archivos. La comprobación se reproduce con `check_forest.py original.glb candidato.glb evidencia-main.zip`, NumPy y SciPy. Las celdas transitables y los cruces se describen en los informes adjuntos. La comprobación numérica del candidato sigue pendiente de contraste en el juego ejecutado.

Los seis nodos cercanos usan las ilustraciones de madera y cantera del donante. Se preservan los nueve renderizadores funcionales de Main y las posiciones de sus vértices necesarios para contacto y selección. Cada estructura dibuja dos triángulos visibles. Los tres suelos de cantera siguen adaptándose individualmente al terreno. Las cinco imágenes originales incrustadas en la biblioteca de nodos se retiran con el GLB. Las dos especies de fauna conservan sus dos LOD y las cuatro envolventes espaciales.

## Bake y revisión

La fase `integration/world-bake` comparte las verificaciones de ocupación y revisión del flujo existente. Su petición requiere el relevo acordado. No se incluye una petición de ejecución en este cambio. En una copia desechable sobre el SHA exacto, `bake.ps1` verifica los dos archivos de autoría y materializa únicamente los miembros autorizados. La misma ejecución de Unity genera los modelos de fauna y nodos, verifica el número de renderizadores, limpia las sondas y empaqueta los resultados. Las pinturas compartidas de Ciudad deben estar presentes en ese SHA.

El archivo privado `world-product.zip` incluye el manifiesto con SHA-256, blob Git y preimagen de cada ruta y una sola copia de cada blob nuevo. La verificación posterior requiere la carpeta de evidencias, los objetos del donante disponibles y una copia Git completa en el mismo SHA. Ejecutar `python world_product.py verify --checkout COPIA --sha SHA --evidence EVIDENCIA`. El coordinador puede utilizar `store_blobs.py` con los mismos argumentos y su credencial autorizada para almacenar exclusivamente blobs inmutables mediante GitHub REST, incluido el GLB de 49.578.520 bytes. El script revisa el borrador de la PR #201 y carece de operaciones sobre referencias. El manifiesto indica las entradas del cambio de producto, sujetas a revisión del coordinador.

El empaquetado se probó localmente con salidas sintéticas, entradas huérfanas e importadores alterados. Las capturas de la candidata, paridad de navegación, selección, residencia de texturas, rendimiento y aceptación artística requieren el SHA con las salidas reales. Para recuperar el estado anterior se pueden revertir los dos cambios de Mundo en orden inverso. Los blobs de origen figuran en el manifiesto.

