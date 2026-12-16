# Cruces de la Región 1

Fuente de los cruces: `production-region.json` del Main del manifiesto. El GLB original tiene 11.227 nodos y carece de extensiones de física. Cada nodo lateral de barandilla contiene exactamente un nombre y un índice de malla. El candidato conserva ambos nodos y retira la malla de cada uno. También retira de los buffers sus atributos e índices exclusivos.

| Cruce | Barandilla original | Geometría y condición |
| --- | --- | --- |
| Oeste, x = −550, z = 30,74469 | `BLD_CrossingRails_-550.0`, malla 44 | Malla exclusiva sin hijos, animaciones, colisiones ni componentes de identificación. En 176 vértices del tablero original solo varía TEXCOORD_0. |
| Este, x = 450, z = −18,49338 | `BLD_CrossingRails_450.0`, malla 43 | Malla exclusiva sin hijos, animaciones, colisiones ni componentes de identificación. En 176 vértices del tablero original solo varía TEXCOORD_0. |
| Entrada de Valoria, x = 3,3, z = −18,5 | `BLD_CrossingRails_0.0`, malla 42 de Main | Conserva el prefab de piedra, los atributos de su geometría y los UV del tablero. El donante excluye explícitamente este cruce de su pintura regional. Main ya recorta el tablero decorativo anterior bajo el prefab de piedra. |

## Autoridades examinadas

- `RegionOneBlenderLandscape.InstallStaged` rechaza cualquier collider en el GLB ilustrado y enlaza el único `BLD_Terrain`. `ValidateImportedSurface` contrasta las posiciones con la cinta geográfica original. Los índices y posiciones de ese terreno se comprobaron byte a byte.
- `RegionOneResourcePlacement` usa la cinta precalculada de consultas o construye su MeshCollider de certificación con el MeshFilter `BLD_Terrain`. Las dos barandillas quedan fuera de ambas fuentes.
- `RegionOneTerrainRoutes.BuildGrid` indexa exclusivamente los bounds de los renderers con prefijos `Pilot_Pine` y `BLD_ForestMass_`.
- `RegionOneProductionLod.Install` crea grupos para los mismos prefijos de copas cercanas y sus parejas lejanas. Las barandillas carecen de LOD importado y tampoco se registran en este controlador.
- `RegionOneRiberaPilot` y `RegionOneSectorCapacity` construyen colliders transitorios de sus mediciones a partir de `Pilot_Terrain`.
- `ValoriaIntegratedWorld.Pick` usa el raycast de la capa 8 y exige `WorldHotspot` en el collider. `FindTarget` resuelve el ID de esos componentes. Ninguna barandilla posee uno.
- `RegionOneStoneBridge.Build` consulta bounds con el prefijo de barandillas únicamente en |x| < 30 y |z| < 100 relativos al origen. Este filtro solo alcanza el cruce central conservado. Las pinturas laterales se toman de `RegionOneOriginalLandscape.Decal("Bridge", ...)` del donante.
- No se modificó ningún controlador, consulta ni dato de navegación de la PR #194.

Estas son comprobaciones sobre los activos y el código. Queda pendiente el ensayo de rutas y selección en el Unity Player, la inspección del Frame Debugger y la comparación artística en ejecución.
