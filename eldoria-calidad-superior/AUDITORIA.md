# Auditoría del paquete (19-12-2026, local, sin tocar main ni GitHub)

Base: inventario de 437 imágenes de `Unity/Assets/Eldoria` en main `bfba7e5`
(copia sparse local; clon parcial sin red: parte de los blobs no están en local,
así que la evidencia es rutas + referencias en código/docs disponibles).
Nota: en todo `Unity/Assets` hay 671 imágenes; el inventario de 437 solo cubre
`Assets/Eldoria` (fuera quedan p. ej. Bublik, EmaceArt, Holotna).

## 1. Los 2 destinos originales del instalador

- `Assets/Eldoria/ArtTests/LayeredValoria/bastion-stage-1.png` ← `bastion.png`:
  **ERA DE TEST, no del juego jugable.** `docs/VALORIA_LAYERED_ART_TEST.md`:
  escena independiente de captura, «No hay build jugable ni promoción a la
  escena de producción»; la escena integrada no contiene el GUID de
  `LayeredValoriaArtTest` (docs/valoria-main-art-migration). Sustituirlo no
  cambiaba nada que Christian viera jugando. **Retirado del mapa.**
- `Assets/Eldoria/World4XCanon/Resources/World4X/Illustrated/RegionColour.jpg`
  ← `mundo-region1.png`: destino **real** (`RegionOneOriginalLandscape.cs:46`,
  textura `_Region` del material del suelo ilustrado de Región 1, cargada por
  Resources `World4X/Illustrated/RegionColour`), pero **sustitución insegura**:
  original 456×901 (aspecto 0,506) pigmento de mapa completo alineado a la
  geografía/relieve y mezclado con `SurfaceWeights`; el arte nuevo es
  1024×1536 (0,667), no alineado a esa geografía, y el instalador copiaba
  bytes PNG dentro de un archivo `.jpg`. Habría desalineado el Mundo.
  **Retirado del mapa** hasta tener arte con mismo encuadre geográfico y JPEG.

## 2. Clasificación de las 437 (por ruta/nombre/referencias; suma 437)

| Clase | N | Criterio |
|---|---|---|
| Arte visible real del jugador | 192 | Resources/UI/World runtime no técnico ni variante |
| Técnico | 98 | lightmap/normal/AO/smoothness/MetalSmooth/máscaras/weights/distance/pigmento |
| Tests/referencias no jugables | 99 | `ArtTests/` no técnico (90) + OwnerReference/reference/review |
| Duplicados/variantes | 48 | sets VigiliaArt alternativos no referenciados por nombre en runtime local (Premium*/OwnerControls/OwnerUtilities/ApprovedContour/ExperimentalMilitary/CleanRoom salvo profile), `_clean_256`, DepthB10 (superado por B11), jpg duplicados de painterly |

Por carpeta: ArtTests 178 · Resources 90 · BreachWatch 66 · World4XCanon 46 ·
UI 21 · DailyTreasures 20 · Issue186Art 16.

## 3. Imágenes visibles reales prioritarias (rutas exactas, prefijo Unity/Assets/Eldoria/)

- Bastión I: `Resources/ValoriaModular25D/bastion_i.png` (480×314; lo carga
  `RegionOneReferenceNodes.ApprovedValoriaBastion` como fallback).
  **Bastión II–V y `bastion_i_hd` no están como archivos en main**: el asset
  `World4XCanon/Resources/World4X/RegionOnePaintLibrary.asset` los referencia
  por GUID y `docs/valoria-main-art-migration/asset-identities.json` los sitúa
  en `Unity/Assets/Experimentos/ValoriaModular25D/...`, fuera de main y del
  inventario. Sin esos archivos no hay destino que sustituir en el repo.
- Ciudad/HUD: `Resources/ValoriaModular25D/UI/CoronaBrecha/icon_{city,resources,army,world,heroes,hammer,scroll,supplies,task}.png`,
  `activity_panel_wide.png`, `action_arcane.png`, `nav_medallion.png`,
  `identity_crest.png`; `BreachWatch/Resources/VigiliaArt/FreshArt/{wood,stone,food}.png`;
  `UI/ValoriaRoyalHUDV1/Sprites/Recovered/*.png` (21, nombres hash).
- Mundo Región 1: `World4XCanon/Resources/World4X/Illustrated/{RegionColour.jpg,Fir,Bridge,Camp,Crag,Ridge,Ruin,AshStalker,Wolf,NearFeatures,MarginAtlas}.png`,
  `World4XCanon/Resources/World4X/ValoriaRegion{Grass,Earth,Slate,Water}.jpg`,
  `ValoriaRegion{Grove,ArbolAntiguo,ArboledaAntigua}.png`,
  `ValoriaChapterFault.png`, `ValoriaChapterSealedFault.png`,
  `ValoriaHunterCache.png`, `World4XCanon/NearResourcePaint/{Quarry,Timber}.png`,
  `World4XCanon/CreaturePaint/{Boar,Spawn}.png`.
- Héroes: `Resources/EldoriaV41/heroes-hall-{clean-v1.png,illustrated-v2.jpg}`,
  `aldric-face.png`, `hero-{locked,support}.png`, `HeroesApprovedMaster.png`;
  `BreachWatch/Resources/VigiliaArt/Heroes/canonical_lyra_illustration.png`;
  `Resources/ValoriaModular25D/UI/CoronaBrecha/{arquera,arquera_veterana}.png`,
  `aldric_guardian.jpg`; `Resources/UI/AldricDialogue/aldric_*.png` (4).
- Correo: `BreachWatch/Resources/VigiliaArt/MailboxArtwork/sealed_letter.png`;
  `Resources/EldoriaV41/mail-{battle,card,march,narrative,reward,system}.png`.
- Vigilantes: `Resources/EldoriaRetention/vigilant-*.png`,
  `vigilants-{illustration,painterly-v2,compass}.png`, `scout*.png`,
  `DepthB11/*.png` (7).
- Arcón/tesoros: `DailyTreasures/Resources/DailyTreasureArt/treasure_{closed,opened}_512.png`,
  `resource_{food,stone,wood,hourglass}.png`;
  `DailyTreasures/Resources/DailyTreasureCeremonies/*.png` (7);
  `Issue186Art/Resources/Issue186ResourceArt/pack_*.png` (12).

## 4. Mapa del instalador tras la auditoría

Solo correspondencias inequívocas, mismo uso y aspecto cuadrado, destino real
referenciado en runtime: 5 iconos (madera/piedra/comida → FreshArt del HUD;
héroes → icon_heroes; martillo → icon_hammer).
Fuera, por ambiguos o aspecto distinto: bastion (540×594 vs bastion_i 480×314,
pivote de puerta calibrado), mundo-region1 (ver §1), edificios
(cuartel/forja/granero/mercado/casas/fuente/puerta/carro: sin sprite destino
individual en main; la ciudad es modular/procedural), pinos/ruina/cantera/
aserradero (aspecto difiere 8–17 % de Fir/Ruin/Quarry/Timber y pivotes de
worksite), i-arqueros (≠ icon_army), i-misiones (icon_task vs icon_scroll),
i-mochila (icon_supplies se usa como cara del botón de correo),
i-arcon/i-brecha/i-sol/i-marcha/brecha/valoria-bastion1/mundo (sin destino
equivalente seguro).
