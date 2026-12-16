# Dependencias compartidas de terreno

Los tres activos están en `Unity/Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/`, pertenecen al árbol de Ciudad `3bddd6dfe33f7f027be0411a6228ea7a405f20e3` y se importan como Texture2D sRGB con repetición. El metadato de la carpeta y las tres parejas imagen/meta son siete rutas de solo lectura. Se verificaron los siete blobs directamente en el árbol de Ciudad y el propietario del bloque confirmó los consumidores.

| Textura | GUID | Ciudad, escena integrada `Valoria_City_World_UI` | Modo Mundo de la misma escena |
| --- | --- | --- | --- |
| BastionMeadow.jpg | a02ba53366a244ceabb6c5a905837b5c | Difuso de capas 0 y 1 de CityGround.asset | Material ValoriaWorldGroundPaint, propiedad _MeadowBrush. Se enlaza al shader de las superficies de prado del GLB original. |
| HaulersEarth.jpg | b226650166c149e18575251914c3a680 | Difuso de la capa 2 de CityGround.asset | Propiedad _PathEarth para el interior del camino definido por la máscara canónica. |
| OrganicCobbleRoad.png | 1a70b59fc9a14c689016de9e1c536a29 | Material de pavimento del renderer 718051767 | Propiedad _PathCobble para las zonas próximas al bastión y dentro del camino ya existente. |

Las tres referencias de Mundo tienen fileID 2800000. El presentador regional lee las texturas y las asigna a sus materiales de Mundo. No escribe en sus importadores, en sus píxeles, en los layers de terreno ni en la escena de Ciudad. La modificación de CityGround.asset y los componentes Terrain 1423032818 y TerrainCollider 1423032817 pertenecen únicamente al bake de Ciudad. El kit de Mundo omite las siete rutas del payload y comprueba su identidad antes de ensamblar.
