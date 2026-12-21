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

## 5. Tercera tanda: fondos Héroes/Correo/Vigilantes (20-12-2026, solo local)

Verificación en código de main (`bfba7e5`) antes de producir arte.
Confirmados en runtime y sustituidos (11 destinos nuevos; instalador 32):

| Destino | Tamaño/formato | Evidencia de uso |
|---|---|---|
| `Resources/EldoriaV41/heroes-hall-illustrated-v2.jpg` | 1600x900 JPEG | `HeroesApprovedDestination.cs:643`: placa del Salón de Héroes (recorte cover centrado) |
| `Resources/EldoriaV41/heroes-hall-clean-v1.png` | 1536x1024 PNG | `HeroesApprovedDestination.cs:641`: fondo de perfiles y fallback del Salón |
| `BreachWatch/Resources/VigiliaArt/MailboxArtwork/sealed_letter.png` | 1536x1024 PNG RGBA | `BreachWatchMailboxEmptyArtwork.cs:14`: ilustración del buzón vacío, instalada por `BreachWatchMailboxBridge` |
| `Resources/EldoriaRetention/vigilants-painterly-v2.png` | 1536x1024 PNG | `RoyalGoldV3EarlyRetentionScreens.cs:448`: cuadro principal; activa DepthB11 por nombre/tamaño (`RoyalGoldV3VigilantsParallax.cs:131`) |
| `Resources/EldoriaRetention/DepthB11/clean_backdrop.png` | 1536x1024 PNG | `RoyalGoldV3EarlyRetentionScreens.cs:453,1507-1511`: es el fondo que se muestra cuando B11 materializa |
| `Resources/EldoriaRetention/DepthB11/{left_castle,bridge,right_castle,left_rock,right_cliff,near_cliff}.png` | 463x395, 534x317, 611x499, 608x551, 741x706, 920x377 PNG RGBA | `RoyalGoldV3VigilantsParallax.cs:142`: 6 planos de parallax sobre el fondo limpio |

Hallazgo clave: sustituir solo `vigilants-painterly-v2.png` **no** cambiaría
lo visible en Vigilantes, porque con B11 presente se muestra
`clean_backdrop` + planos. Los 8 archivos nuevos derivan de un único cuadro
nuevo con la misma composición/ruta: planos recortados con los `DepthUv`
exactos del código (los recortes coinciden al píxel con el tamaño de cada
plano original) conservando el alfa original, y fondo limpio con las
siluetas difuminadas como el original. Recomposición verificada en local
(diferencia media 1,11/255 frente al cuadro nuevo). El minijuego (escalera
de 25 etapas, guardianes, combate) no se toca: solo cambian imágenes.

Descartados en esta tanda, con motivo:
- `vigilants-painterly.jpg` (512x512) y `vigilants-illustration.png`
  (640x640): solo fallback si falta `vigilants-painterly-v2`
  (`RoyalGoldV3EarlyRetentionScreens.cs:449,458`); con el cuadro presente
  no se cargan en pantalla.
- `vigilants-compass.png` (128x128): emblema del botón de acceso
  (`RoyalGoldV3EarlyRetentionScreens.cs:407`), no un fondo.
- `mail-{battle,march,narrative,reward,system}.png` (~128px): iconos de
  fila de mensaje (`RoyalGoldV41MailboxScreen.cs:1147-1151`), no fondo.
- `mail-card.png` (1062x166): grano de pergamino tras el diálogo
  (`RoyalGoldV4DialogueArt.cs:158`, sliced borde 20) y filas antiguas que
  el tema oculta; no es el fondo del correo.
- El fondo real del buzón es `activity_panel_wide` (CoronaBrecha,
  `RoyalGoldV41MailboxScreen.cs:282`), compartido con muchas pantallas:
  fuera de esta tanda para no cambiar otras pantallas sin decidirlo.

Sin compilar ni capturar en Unity (PC apagado): queda verificar
antes/después en Unity/móvil cuando vuelva, con la misma partida y
resolución, en Salón y perfiles de Héroes, buzón vacío y Vigilantes
(parallax y escalera sobre la ruta).

## 6. Cobertura pantallas Bastión I-V (20-12-2026, local, v4)

Respuesta honesta: NO, los 32 destinos no cubrían todas las pantallas.
Superficies reales en main (RoyalHUD/BreachWatch/HeroesUI/DailyTreasures/
World4XCanon): ciudad/HUD, reino, detalle edificio, misiones/crónicas,
modal, ajustes/interfaz, nombre jugador, diálogo Aldric/narrativa,
construir, ejército/entrenamiento, marcha, producción, héroes salón/
perfiles/equipo/habilidades/talentos, correo lista/vacío/informes,
inventario/Arcón/mochila, tesoros calendario/ceremonia/hitos,
retención/Vigilantes escalera/guardianes, exploradores/scout, encuentro/
Engendro, ranking, tutorial, mundo Región 1 nodos/terreno/Brecha.

Cuarta tanda: +23 destinos visibles prioritarios (instalador 55):
paneles compartidos CoronaBrecha (activity_panel_wide, action_arcane,
panel_obsidian, top_velvet_ribbon, portrait_ring, wallet_inset),
entrenamiento/marcha (training-landscape, march-scenery), iconos correo
(mail-battle/march/narrative/reward/system), nodos mundo
(Bridge/Camp/Crag/Ridge/AshStalker/Wolf) e iconos tesoros
(resource_wood/stone/food/hourglass). Reinterpretación Ocaso desde el
original: misma silueta/alfa/tamaño, violeta Brecha intacto.
Preview: preview/cobertura-v4-antes-despues.png.

Siguen pendientes (no cubiertos): retratos Aldric/Lyra/Engendro/guardianes,
equipo/habilidades/talentos héroes, ceremonias/hitos tesoros, packs
Arcón Issue186, scout/exploradores, ranking, tutorial mano/halo,
terreno/pigmento Región 1 (RegionColour y atlas), Bastión II-V fuera
del repo, sprites Recovered HUD (21 hash), superficies BreachWatch
FreshArt/CleanRoom/Premium (variantes, uso por confirmar en Unity).
Sin compilar ni capturar hasta que vuelva el PC.

## 7. Quinta tanda: ceremonias/hitos + emblemas (21-12-2026, local, v5)

Verificación en código de main (`bfba7e5`) antes de producir arte.
Ceremonias (`DailyTreasures/Resources/DailyTreasureCeremonies/`, 7 archivos):
confirmados en runtime y sustituidos (4): `explorers_stage` y
`vigilants_stage` (1376x768; `DailyTreasurePanel.cs:1685-1694`
MilestoneArtResource, hitos scout/Vigilantes), `shared_ornament`
(1376x768; `:512-513`, marco 9-slice de la ceremonia, bordes 90px) y
`canonical_lyra_illustration` (1086x1448; `:1509-1510`, retrato principal
de la ceremonia de Lyra; identidad/pose/equipo conservados, faja turquesa
y oro Ocaso). Centros de texto en vivo vacíos (pergamino y escudo).

Descartados de ceremonias, con motivo:
- `bastion_stage`: nunca se carga; MilestoneArtResource devuelve null
  para Bastión a propósito (`:1695-1698`, la ciudad real debe verse).
- `lyra_stage`: se carga pero se oculta siempre que existe la ilustración
  canónica (`:1460-1465`), que está en main; sustituirlo no se vería.
- `canonical_lyra_bust`: solo fallback si no hay retrato (`:1450-1452`);
  con la ilustración presente no se muestra.

Packs del Arcón (`Issue186Art/Resources/Issue186ResourceArt/pack_*.png`,
12): uso runtime **verificado** — `ResourceRewardRules.SpriteKey`
(RewardExperienceRules.cs:86-91) genera la clave por recurso/nivel y
`Issue186BagOverlay.cs:479` los pinta en la mochila/Arcón vía
`Issue186ArtKit.BindPacket`; la denominación es texto en vivo. Pero los
originales **no están en el clon local** (blobs ausentes del clon parcial,
sin red en esta sesión; tampoco el manifiesto `issue186_manifest.json`
con tamaños), así que no se pueden igualar tamaño/alfa/silhueta exactos.
No se inventan destinos: quedan pendientes hasta tener los originales.
Lo mismo aplica a `badge_*` y al tutorial mano/halo de esa carpeta
(la mano consta 386x245 en un comentario de Issue186ArtKit.cs, pero sin
original no hay alfa exacto que conservar).

Sustitutos verificables de la lista de pendientes (scout): emblemas
`scouts-crest` y `vigilants-compass` (128x128, originales en local),
cargados en runtime como insignia de ceremonia
(DailyTreasurePanel.cs:1319-1321) y emblema de acceso
(RoyalGoldV3EarlyRetentionScreens.cs:407-408); azul real → esmalte
turquesa Ocaso, oro enriquecido, alfa intacto. El resto de scout
(painterly/parchment/medallions/action-skin/vignettes) también carece
de originales en local. Ranking: sin assets en el inventario de main
(no hay rankings falsos); nada que sustituir.

Instalador: 55 → 61 destinos (+6). Cobertura reconciliada: 61 destinos
de 192 imágenes visibles reales auditadas (§2); NO es cobertura casi
cerrada. Siguen pendientes: packs/badge/tutorial Issue186 (originales
fuera del clon local), resto de scout, retratos Aldric/Engendro/
guardianes (Lyra ceremonia hecha; su retrato de Héroes sigue pendiente),
equipo/habilidades/talentos héroes, terreno/pigmento Región 1
(RegionColour y atlas), Bastión II-V fuera del repo, sprites Recovered
HUD (21 hash), superficies BreachWatch FreshArt/CleanRoom/Premium por
confirmar en Unity. Sin compilar ni capturar (PC apagado): preview de
destinos reales `preview/antes-despues-v5.png`, no captura Unity.
Paquete `workspace/eldoria-calidad-superior-v5.zip`, solo local,
esperando el sí de Christian para subir a `art/calidad-superior`.

## 8. Sexta tanda: militar BreachWatch + marco/reloj Tesoros + Aldric (21-12-2026, local, v6)

Verificación en código de main antes de producir arte; solo destinos con
original en el clon local (tamaño/alfa/silueta exactos comprobables) y uso
runtime confirmado. +9 destinos (instalador 61 → 70):

| Destino | Tamaño | Evidencia de uso |
|---|---|---|
| `BreachWatch/Resources/VigiliaArt/ExperimentalMilitary/{primary,secondary}_{plain,etched,ornate}.png` (6) | 192x84, 300x110, 332x176 | `MilitaryFrameImage.cs:11,31-38` carga la familia según tamaño del control; `RoyalGoldV3ManagementScreens.cs` lo instancia en botones/marcos de entrenamiento-marcha (Button/Frame/TrainingPaper, p. ej. :1782,1800,1849) |
| `DailyTreasures/Resources/DailyTreasureArt/valoria_frame_main_512.png` | 512x512, 9-slice borde 46 | `DailyTreasurePanel.cs:498-499` lo carga; `:620-625` perímetro Bastión y `:2004-2034` placa de ceremonia |
| `DailyTreasures/Resources/DailyTreasureArt/resource_hourglass_clean_256.png` | 256x256 | `DailyTreasurePanel.cs:331-357` LoadUnifiedResourceEmblem: para el reloj no hay FreshArt y este `_clean_256` gana al `resource_hourglass` de v4 (que queda fallback) |
| `UI/ValoriaRoyalHUDV1/Sprites/Recovered/AldricPortraitOriginal.jpg` | 96x96 JPEG | GUID en prefabs RoyalGoldHUD/ModalWindow; `RoyalNarrativePresentation.cs:72,109-110` lo pinta como cara de Aldric y `RoyalGoldV4DialogueArt.cs:384-386` lo reutiliza antes que `aldric_neutral` |

Arte: reinterpretación Ocaso desde cada original (esmalte azul real →
turquesa profundo, oro enriquecido, brillo superior suave; Aldric con
grado cálido/turquesa conservando identidad/pose/encuadre), mismo tamaño,
silueta y alfa idéntico píxel a píxel en los PNG, centros de texto en
vivo vacíos, primario más luminoso que secundario (estados distintos).
Preview de destinos reales: `preview/antes-despues-v6.png` (no captura
Unity; Aldric ampliado x3 solo en la preview).

Reconciliación de cobertura: los 6 militares y el reloj `_clean_256`
estaban en §2 como duplicados/variantes y resultan runtime real; la
clasificación se corrige: visibles reales 192 + 7 = 199. Instalador:
70 destinos de 199 imágenes visibles reales reconciliadas. NO es
cobertura casi cerrada.

Descartados en esta tanda, con motivo (no se sustituye lo que no se ve):
- Lyra en Héroes (`BreachWatch/.../Heroes/canonical_lyra_illustration`):
  byte-idéntica a la de ceremonias (ya sustituida en v5) y solo fallback
  si falta aquella (`BreachWatchHeroesBridge.cs:88-91`); sustituirla no
  se vería. El retrato de Lyra que se pinta sale de la ilustración
  canónica ya hecha.
- FreshArt resto (castle/helm/raven/swords/paneles), CleanRoom (solo
  comparación diagnóstica `BreachWatchHud.cs:185`; la identidad la
  construye Corona), PremiumMedallions/PremiumSurfaces/OwnerControls/
  OwnerUtilities/ApprovedContour: sin carga runtime en el código local.
- Placas `nav_sculpted_medallion`/`portrait_forged_iron`/
  `valoria_burgundy_banner`/`action_antique_bronze`
  (`BreachWatchMaterialLibrary.cs:247-257`): esos PlateType no se
  instancian, y Action se sobrescribe con `action_arcane`
  (`BreachWatchHud.cs:602-608`). Ocultas.
- `valoria_frame_card_256`/`valoria_frame_button_512x128`:
  `ApplyAuthoredFrame` pone `sprite=null` (`DailyTreasurePanel.cs:369-377`);
  no se pintan. `resource_{wood,stone,food}_clean_256` y
  `ResourceIcons/*`: fallback tras FreshArt. `lion_crest`: lo carga
  `BreachWatchIdentityPresentation.cs:27` pero no hay llamador runtime
  en el código local; sin confirmar, fuera.
- Recovered HUD restantes (20 hash): sin referencias GUID en
  escenas/prefabs/código locales; no confirmables. Solo Aldric entra.

Siguen pendientes: packs/badge/tutorial Issue186 y resto de scout sin
originales en el clon local, retratos Engendro/guardianes y Aldric de
Héroes/diálogo `aldric_*` (originales fuera del clon), equipo/
habilidades/talentos (arte procedural/atlas sin original local),
terreno/pigmento Región 1 (RegionColour y atlas, alineación geográfica),
Bastión II-V fuera del repo, 20 sprites Recovered hash sin referencias,
superficies BreachWatch sin carga runtime confirmada (arriba) y
verificar antes/después en Unity/móvil cuando vuelva el PC. Sin
compilar ni capturar (PC apagado). Paquete
`workspace/eldoria-calidad-superior-v6.zip`, solo local, esperando el sí
de Christian para subir a `art/calidad-superior`; nada subido a GitHub.

## 9. v9 SOLO retratos + separación del teatro v7 (21-12-2026, local)

Corrección de Christian: pidió «retrato», no «teatro». Riesgo confirmado:
el paquete v8 acumulativo incluía los fondos teatro v7
(`heroes-hall-illustrated-v2.jpg` 626686 B, `heroes-hall-clean-v1.png`
2972759 B). En v9 esos dos destinos vuelven byte a byte a los fondos v6
(md5 1bf9f6cb…/6f4a4ede…, verificados contra
`eldoria-calidad-superior-v6.zip`) y el teatro v7 se conserva fuera de
las rutas del instalador en `preview/teatro-v7-opcional/`. Aprobar
«sube los retratos» ya no cuela el teatro.

Qué retrato se pinta de verdad (código de main):
- Aldric diálogo: `RoyalGoldV3CinematicFinish.cs:38-41` carga
  neutral/firme/preocupado/sereno; mood por defecto 0 y sin llamador de
  `SetAldricPortraitMood` en main ⇒ el pintado es neutral; las otras 3
  quedan listas con expresión distinta (no copias). 512x512 RGBA.
  Defecto v8 corregido: su alfa no era máscara (zonas semitransparentes
  ⇒ cejas/boca blancas sobre fondo claro); v9 usa la misma silueta con
  interior opaco. Originales de diálogo no están en el clon local
  (blobs ausentes), tamaño según v8.
- Aldric tarjeta Héroes/marcha: `RoyalGoldV41SourceArt.cs:15`
  HeroPortrait("aldric") → `aldric_guardian.jpg` 576x768 (tamaño en
  docs/valoria-main-art-migration/ui-art.md). Nuevo destino.
- Aldric avatar HUD: `BreachWatchHud.cs:1877` → `aldric_avatar.png`
  128x128. Nuevo destino.
- Aldric 96x96 `AldricPortraitOriginal.jpg` (ya contado en v6).
  Corrección local v9 (antes de enseñarla): la primera derivación desde
  el neutral quedó mal centrada (solo pelo/frente/ojos al borde
  inferior, avatar ilegible). Ambos rehechos como recorte cuadrado
  (0,64)-(576,640) del `aldric_guardian.jpg` v9, que encaja mejor que
  el neutral para cuadrado opaco: cara completa centrada, ojos en el
  tercio superior (~37 % de la altura), barbilla visible y
  hombros/armadura abajo. Verificados a tamaño real y ampliados.
  Cuadrado opaco en ambos (PNG RGBA con alfa 255; JPEG sin alfa): el
  alfa original no consta en el clon local, no se inventa máscara.
- Lyra: en Héroes se pinta el recorte de busto (x .25, y .56, .50x.44)
  de `DailyTreasureCeremonies/canonical_lyra_illustration`
  (`BreachWatchHeroesBridge.cs:88-103`), la misma de la ceremonia
  (1086x1448 cuerpo entero, ya contada en v5); v9 la mejora manteniendo
  pose/encuadre y alfa original exacto. La copia
  `BreachWatch/.../Heroes/canonical_lyra_illustration` es byte-idéntica
  (md5 34eeab1a…) y solo fallback: no entra ni se cuenta (§8).
  Diálogo Lyra: modelo 3D vía LyraPortraitProvider o recorte 148x180 de
  `HeroesApprovedMaster` (atlas 1536x1024 con iconos/futuros héroes):
  no se sustituye el atlas entero, quedaría roto el resto de recortes.
- Maelis: sin archivo ni referencia en main (búsqueda en código e
  inventario: cero). No se inventa destino; bloqueada como en v8.
- `aldric-face.png` (138x234): ninguna referencia en código de main;
  v8 lo sumó a la cobertura sin evidencia runtime. Sale del instalador
  v9; copia en `preview/retratos-v8-opcional/`.
- Fuera de alcance retratos de héroes, pendientes: arquera/
  arquera_veterana 526x800 (entrenamiento, originales fuera del clon),
  hero-locked/hero-support (siluetas de huecos bloqueados), atlas
  HeroesApprovedMaster, Engendro/guardianes.

Cobertura reconciliada: 70 (v6) + neutral/firme/preocupado/sereno/
guardian/avatar = 76 de 199 destinos visibles reales; Lyra canónica y
Aldric 96 ya contaban. NO es cobertura casi cerrada. Preview de
destinos reales `preview/despues-retratos-v9.png` (solo
después/destinos: sin «antes» reales en el clon local; no captura
Unity). Sin compilar ni capturar (PC apagado). Paquete
`workspace/eldoria-calidad-superior-v9.zip`, solo local; nada subido a
GitHub ni fusionado a main.

## 10. v10/v11 SOLO retratos (21-12-2026, v11 aprobada por Christian)

v10: Aldric veterano con expresiones neutral/firme/preocupado/sereno
claramente distintas (512x512, alfa exacto v9), tarjeta guardian
576x768, avatar HUD 128 y Lyra cuerpo entero 1086x1448 (alfa exacto).
v11: Christian eligió retratos más estilizados tipo gran estudio móvil:
mismos destinos, encuadre y alfa exacto que v10, formas claras, color
vibrante Ocaso turquesa/oro y legibilidad en tamaño pequeño. Sin teatro
de Héroes y sin retrato de Maelis inventado (sin destino en main).
Cobertura reconciliada sin cambio: 76 de 199 destinos visibles reales;
NO es cobertura casi cerrada. Preview de destinos reales
`preview/antes-despues-retratos-v11.png` (no captura Unity). Binarios en
`workspace/eldoria-calidad-superior-v11.zip`; la rama solo admite texto
(instalador, README y esta auditoría). Sin compilar ni capturar en
Unity hasta que vuelva el PC de Christian.
Pendientes: packs/badge/tutorial Issue186 y resto de scout sin
originales en el clon local, retratos Engendro/guardianes,
equipo/habilidades/talentos, terreno/pigmento Región 1, Bastión II-V
fuera del repo y superficies BreachWatch sin carga runtime confirmada.

## 11. v12 Vigilantes estilizado: Engendro/guardianes (21-12-2026, local, sin subir)

Originales verificados contra main `bfba7e5` (los blobs de
`Resources/EldoriaRetention` no están en el clon sparse local; se leyeron
del repo público de Christian en solo lectura, sin subir nada) y uso
runtime en `RoyalGoldV3EarlyRetentionScreens.cs`. +7 destinos
(instalador 76 → 83 de 199 visibles reales reconciliados; NO casi cerrado):

| Destino | Tamaño | Evidencia |
|---|---|---|
| `Resources/EldoriaRetention/engendro-reference-v3.png` | 1254x1254 RGBA | `:542` carga; `:1604,1627-1634` se pinta en etapa 15, UV completo |
| `vigilant-guardian-coraza-v5.png` | 128x128 | `:604,1605` etapa 5 |
| `vigilant-guardian-umbral-v5.png` | 128x128 | `:605,1606` etapa 10 |
| `vigilant-guardian-centinela-v5.png` | 128x128 | `:606,1607` etapa 20 |
| `vigilant-guardian-vigia-v5.png` | 128x128 | `:607,1608` etapa 25 |
| `vigilant-corrupt-patrol.png` | 384x384 RGBA | `:603,1609` etapas no guardián |
| `guardian-banner-v4.png` | 887x1774 RGBA | `:475,1680-1698` sobre el guardián actual; recorte UV `:501` conservado |

Arte en el estilo v11 aprobado (estilizado gran estudio móvil, formas
claras, color vibrante, legible en pequeño): Engendro conserva pose,
cráneo hueso y llamas violeta Brecha (no turquesa); guardianes dejan de
ser estatuas de bronce apagado y pasan a acero/oro con esmalte turquesa
Ocaso, equipo y pose de cada uno intactos y distintos entre sí;
patrulla con gambesón carmesí y grieta violeta en el escudo; estandarte
carmesí/oro con calavera. Tamaño exacto del destino y caja alfa/anclaje
del original conservados; la silueta es la del dibujo nuevo (alfa
recortado de la figura estilizada, no píxel a píxel el alfa viejo, para
no amputar garras/capas nuevas). Preview de destinos reales con fila a
64 px: `preview/antes-despues-v12.png` (no captura Unity).

Descartados en esta tanda, con motivo:
- `engendro-portrait.png` (960x720 opaco): solo fallback si falta
  `engendro-reference-v3` (`:543-546`), que está en main; no se pinta.
- Equipo/habilidades/talentos de héroes: sin destino de imagen. En
  `HeroesUI/HeroesApprovedDestination.cs`, `HeroesEquipmentArt.cs`,
  `HeroesSkillCards.cs` y `HeroesTalentArt.cs` son trazos/superficies
  procedurales en código (los únicos `Resources.Load` son fuentes,
  `wallet_inset` y `HeroesApprovedMaster`, ya tratados); no hay archivo
  que sustituir sin tocar código/sistemas. Pendiente con motivo.

Siguen pendientes: packs/badge/tutorial Issue186 y resto de scout,
equipo/habilidades/talentos (procedural), terreno/pigmento Región 1,
Bastión II-V fuera del repo, sprites Recovered hash sin referencias,
superficies BreachWatch sin carga runtime confirmada y verificar
antes/después en Unity/móvil cuando vuelva el PC. Sin compilar ni
capturar (PC apagado). Paquete `workspace/eldoria-calidad-superior-v12.zip`,
solo local, esperando el sí de Christian; nada subido a GitHub.

## 12. v14 integración y cobertura reconciliada: 185/185 (21-12-2026)

Corrección de denominador: el 83/199 de v12/v13 no reconciliaba. Los
ledgers `ledger-ciudad-mundo.md` (77 visibles pendientes: ciudad 58 +
mundo 19) y `ledger-pantallas.md` (33 visibles pendientes) solapan en
8 destinos, así que el total visible real único es 83+77+33-8=185, no
199. Errores que lo inflaban/desinflaban: Bastión II-V y bastion_i_hd
contados fuera del repo cuando están en main en
`ArtTests/ValoriaReferenceClean/Integration/ValoriaCityPaint/` (runtime
de producción pese a la carpeta, GUID verificados contra
RegionOnePaintLibrary); distritos de ciudad, scout, packs Issue186,
atlas HeroesApprovedMaster, world_rune, informes_encuentros,
slate/burgundy (sí se pintan en Tesoros) y bastion_stage (pantalla de
nombre) contados como test/duplicado/sin carga.

Integración v14: manifiestos ciudad 58 + mundo 19 + pantallas 33 = 110;
dedupe de los 8 solapes -> 102 únicos nuevos, sin solape con los 83
previos. Criterio de solape: alfa original exacto manda (arquera y
arquera_veterana de ciudad; las de pantallas estrenaban silueta más
estrecha) y en empate la versión pantallas documentada (guante_guia,
informes_encuentros, patio_de_instruccion, world_rune, slate_resource,
burgundy_action). Arte en `ArteSuperior/destinos/v14/<ruta en Eldoria>`
y 102 entradas nuevas en el instalador (total 185).

Validación contra originales de main bfba7e5 (píxel a píxel):
destino+.meta 185/185; v14 tamaño exacto 102/102, formato 102/102,
alfa exacto o sin-alfa como el original 102/102. Previos sin cambio:
tamaño 78/83 (5 iconos iniciales 140x143 frente a 288/256) y alfa
distinto en 34/83 por silueta nueva documentada. Mundo: RegionColour,
NearFeatures, CoronaFaultPigment y MarginAtlas solo regrado puntual
alineado con alfa exacto (exceso violeta b-g -1,54 -> -1,55;
luminancia RegionColour 104,6 -> 100,4); las máscaras de datos puras
(SurfaceWeights y familia) no se tocan.

Resto del inventario 437: 252 no visibles como principal = 30 fallback,
1 sin confirmar (lion_crest, sin llamador runtime localizado; si Unity
lo confirma visible, denominador 186 y falta 1) y 221 técnico/datos,
duplicado, test o sin carga (Recovered hash 20, FreshArt/CleanRoom/
Premium sin carga, ArtTests no-runtime). Procedural sin archivo
(equipo/habilidades/talentos, ranking, placas) queda fuera del
denominador: imposible por sustitución, solo código de presentación.
Caveats para Unity: bastion_5 puede ocultarlo el modelo 3D en el Mundo,
mail-card está en lista de retirados, manifiesto Issue186 hay que
actualizarlo con los sha256 de VALIDACION-v14.txt. Preview combinada
`preview/antes-despues-v14-combinada.jpg`. Paquete v14 local, sin
compilar/capturar (PC apagado), sin subir ni fusionar.
