# Eldoria — Calidad superior (solo arte)

Petición: coger el juego tal cual, quitar los gráficos y poner gráficos de calidad
superior, manteniendo todo como está excepto el arte.

## Qué es esto
- Inventario de assets gráficos de `Assets/Eldoria` en main: `inventario-assets-main.txt` (437 imágenes; en todo `Unity/Assets` hay 671).
- `AUDITORIA.md`: auditoría local del paquete (evidencia, conteos, destinos prioritarios).
- `ArteSuperior/`: arte nuevo de la dirección aprobada (Bastión, mundo Región 1, edificios, iconos).
- Instalador Unity: `Assets/EldoriaCalidadSuperior/Editor/InstalarCalidadSuperior.cs`.
  Menú **Eldoria > Calidad Superior > Instalar arte**: sobrescribe cada imagen en su
  misma ruta y nombre, conservando su `.meta` (GUID, pivote e importación intactos),
  con copia `.bak` del original. No toca código, escenas, pantallas, posiciones ni sistemas.

## Estado honesto (tras auditoría 19-12-2026)
- El mapa original de 2 imágenes **no era válido**: `bastion-stage-1.png` era de
  `ArtTests` (test sin promoción a producción; sustituirlo no se veía jugando) y
  `RegionColour.jpg` es real pero es el pigmento geográfico del Mundo (456×901);
  el arte nuevo no alinea con esa geografía y era PNG dentro de un `.jpg`.
  Ambos retirados. Detalle y evidencia en `AUDITORIA.md`.
- De las 437: 192 arte visible real, 98 técnico (lightmaps/normales/AO/máscaras),
  99 tests/referencias, 48 duplicados/variantes.
- El instalador ahora mapea solo 5 iconos inequívocos de mismo uso/aspecto
  (madera/piedra/comida del HUD, héroes, martillo). El resto del arte nuevo no
  tiene destino seguro sin arte a medida: Bastión II–V ni siquiera están como
  archivos en main (GUIDs hacia `Assets/Experimentos`, fuera del repo), y los
  edificios de la ciudad no tienen sprite destino individual.
- Falta: arte superior hecho a medida de los destinos reales prioritarios
  (lista en `AUDITORIA.md` §3) con mismo encuadre/aspecto/pivote, y compilar/
  capturar en Unity cuando vuelva el PC/runner. Corrección y arte a medida subidos a la rama art/calidad-superior (texto; binarios en el zip), main intacto.

## Arte a medida (19-12-2026, aprobado por Christian)
13 destinos reales prioritarios con dimensiones exactas del destino en main,
encaje sin deformar anclado abajo-centro, en `ArteSuperior/destinos/` y en el
mapa del instalador (total 18 con los 5 iconos anteriores): icon_city,
icon_army, icon_world, icon_resources, icon_task, icon_supplies, icon_scroll,
nav_medallion, Fir, Ruin, Quarry, Timber, treasure_closed_512.
Previews: `preview/antes-destinos-reales.png` y
`preview/despues-destinos-reales.png`.
Fuera a propósito: RegionColour (pigmento geográfico), Bastión II-V (fuera
del repo) y fondos de pantalla (héroes/correo/Vigilantes) pendientes de arte
a su encuadre exacto.

## Pendientes cerrados (19-12-2026, noche)
Arte a medida desde el original de main, misma silueta, encuadre y caja alfa
que el destino (21 destinos en el instalador):
- `bastion_i` 480x314: Bastión I humilde en reconstrucción, ancho, puerta
  centrada, andamios y ruina a la izquierda, banderas Ocaso turquesa/oro.
  Sustituye al destino anterior, que era una ciudadela grandiosa impropia
  de Bastión I y no estaba en el mapa.
- `identity_crest` 580x260: es la placa ancha de identidad (centro vacío
  para el texto), no un escudo redondo; ahora esmalte turquesa y oro.
- `treasure_opened_512`: cofre abierto con luz dorada y escudo Ocaso;
  antes era copia exacta del cerrado.
- `icon_scroll` 288x288: pergamino propio; antes era copia exacta de
  `icon_task`, así que dos iconos distintos se veían iguales.
Preview antes/después: `preview/antes-despues-pendientes-v2.png` (destinos
reales, no captura Unity). Sin compilar ni capturar hasta que vuelva el PC.

## Tercera tanda: fondos Héroes/Correo/Vigilantes (20-12-2026)
Subida a la rama `art/calidad-superior` con aprobación de Christian, sin
fusionar a main. Los binarios van en el paquete v3; a GitHub sube el texto. Paquete `workspace/eldoria-calidad-superior-v3.zip` (no pisa
v2). Instalador: 32 destinos (21 anteriores + 11 nuevos). Evidencia de uso
en código de main y descartes en `AUDITORIA.md` §5. Preview de destinos
reales (no captura Unity): `preview/antes-despues-fondos-v3.png`.
- Héroes salón `heroes-hall-illustrated-v2.jpg` (1600x900 JPEG) y perfiles
  `heroes-hall-clean-v1.png` (1536x1024 PNG): mismo salón y encuadre,
  estandartes turquesa con sol/reloj dorado en vez de azul real; centro,
  escalinata y suelo libres para la UI/retratos existentes.
- Correo `sealed_letter.png` (1536x1024 PNG RGBA): misma carta, correa y
  pluma; sello turquesa con sol/reloj dorado en vez de lacre rojo con
  corona. Es la ilustración del buzón vacío; el fondo del buzón
  (`activity_panel_wide`, compartido con otras pantallas) no entra.
- Vigilantes: lo que se ve en runtime es el conjunto DepthB11
  (`clean_backdrop` + 6 planos de parallax) activado por
  `vigilants-painterly-v2.png`; van los 8 archivos (1536x1024 el cuadro y
  el fondo limpio; planos a su tamaño exacto), derivados del mismo cuadro
  nuevo —misma ruta de camino con braseros, castillos y puente, ocaso
  turquesa/oro— con los `DepthUv` y el alfa originales, para que el
  parallax y la escalera de 25 etapas queden intactos.
Fuera a propósito: `vigilants-painterly.jpg` y `vigilants-illustration.png`
(solo fallback si falta el cuadro principal), `vigilants-compass.png`
(emblema 128x128 del acceso, no fondo), iconos `mail-*.png` de fila y
`mail-card.png` (grano de pergamino de diálogo; no son el fondo del
correo), RegionColour y Bastión II-V (como antes). Sin compilar ni
capturar en Unity hasta que vuelva el PC.

## Cuarta tanda: cobertura Bastión I-V (20-12-2026, local v4)
Los 32 destinos no cubrían todas las pantallas. +23 destinos visibles
prioritarios (instalador 55): paneles CoronaBrecha compartidos,
entrenamiento/marcha, iconos de correo, nodos del Mundo e iconos de
tesoros, reinterpretados Ocaso desde el original con misma
silueta/alfa/tamaño. Tabla de cobertura y pendientes en AUDITORIA.md §6.
Preview: preview/cobertura-v4-antes-despues.png. Paquete v4 local,
sin subir a la rama y sin compilar hasta que vuelva el PC.

## Quinta tanda: ceremonias/hitos + emblemas (21-12-2026, local v5)
+6 destinos (instalador 61): explorers_stage, vigilants_stage,
shared_ornament (marco 9-slice) y canonical_lyra_illustration de
DailyTreasureCeremonies, más emblemas scouts-crest y vigilants-compass,
reinterpretados Ocaso (turquesa/oro) desde el original con misma
silueta/alfa/tamaño y centros de texto vacíos. Descartados bastion_stage
(nunca se carga), lyra_stage y canonical_lyra_bust (ocultos/fallback).
Packs del Arcón Issue186: runtime verificado pero originales no
disponibles en el clon local sin red; pendientes, sin inventar destinos.
Detalle en AUDITORIA.md §7. Preview de destinos reales (no captura
Unity): preview/antes-despues-v5.png. Paquete v5 local, sin subir a la
rama y sin compilar hasta que vuelva el PC; espera el sí de Christian.

## Sexta tanda: militar + marco/reloj Tesoros + Aldric diálogo (21-12-2026, local v6)
+9 destinos verificados en código con original en local (instalador 70):
6 marcos militares ExperimentalMilitary (botones entrenamiento/marcha),
valoria_frame_main_512 (placa/perímetro ceremonia Tesoros),
resource_hourglass_clean_256 (el reloj que realmente se pinta) y
AldricPortraitOriginal.jpg (retrato Aldric en diálogo). Ocaso
turquesa/oro desde el original, mismo tamaño/silueta y alfa idéntico,
centros de texto vacíos. Cobertura reconciliada: 70 de 199 visibles
reales (los 6 militares y el reloj salen de duplicados/variantes al
confirmarse runtime). Descartados por ocultos/fallback/sin carga: Lyra
de BreachWatch/Heroes, FreshArt resto, CleanRoom, Premium*, placas
MaterialLibrary, frames card/button, _clean_256 de recursos y 20
Recovered hash sin referencias. Detalle en AUDITORIA.md §8. Preview de
destinos reales (no captura Unity): preview/antes-despues-v6.png.
Paquete v6 local, sin subir a la rama y sin compilar hasta que vuelva
el PC; espera el sí de Christian.

## Séptima tanda local: teatro de Héroes (21-12-2026)
Christian no quedó convencido con el teatro de Héroes. Sustituidos en su mismo
destino/encuadre `heroes-hall-illustrated-v2.jpg` (1600x900) y
`heroes-hall-clean-v1.png` (1536x1024) por un teatro ceremonial premium:
dais semicircular con tres pedestales vacíos, rosetón sol/reloj al atardecer,
rayos volumétricos, estatuas guardianas, braseros y mosaico turquesa/oro.
Sin héroes inventados: Aldric presente, Lyra en III, Maelis en VIII.
Cobertura sigue 70 de 199 destinos (mejora de destinos ya contados).
Preview composición: `preview/antes-despues-heroes-v7.png` (no captura Unity).
Paquete v7 local, sin subir a la rama hasta aprobación.

## v8 retratos heroes
Aldric dialogo 512x512 y aldric-face 138x234 premium, misma identidad. Lyra Heroes no sustituida: original cuerpo entero, nuevo busto cambiaria encuadre. Maelis sin destino retrato en main (bloqueada). Cobertura 72/199.

## v9 SOLO retratos (21-12-2026, local, sin subir)
Christian pidió retrato (no teatro). v9 limpia: el teatro v7 NO va en el
paquete — `heroes-hall-illustrated-v2.jpg`/`heroes-hall-clean-v1.png`
vuelven a los fondos v6 (hash verificado contra el zip v6) y los fondos
teatro v7 quedan guardados fuera del instalador en
`preview/teatro-v7-opcional/`. Retratos: Aldric diálogo neutral/firme/
preocupado/sereno 512x512 (expresiones distintas; neutral es el pintado
por defecto), Aldric tarjeta Héroes/marcha `aldric_guardian.jpg` 576x768,
avatar HUD `aldric_avatar.png` 128x128 y Aldric 96x96 como recorte
cuadrado del guardian v9 (cara completa centrada, ojos en el tercio
superior, barbilla y hombros/armadura visibles; cuadrado opaco, alfa
original no consta en el clon local; corrección del recorte mal centrado
de la primera v9, que solo mostraba pelo/frente/ojos), Lyra canónica cuerpo entero
1086x1448 mejorada (es el retrato que se pinta en Héroes como recorte de
busto y en ceremonia; alfa original exacto).
`aldric-face` sale del instalador (sin referencia runtime localizada en
main; v8 lo contó sin evidencia; copia en `preview/retratos-v8-opcional/`).
Maelis: sin destino de retrato en main, no se inventa. Cobertura
reconciliada: 76 de 199 destinos (no casi cerrado). Preview:
`preview/despues-retratos-v9.png` (solo después/destinos reales: sin
«antes» reales en el clon local; no captura Unity). Paquete `workspace/eldoria-calidad-superior-v9.zip`, solo local,
sin subir a la rama y sin compilar/capturar Unity (PC apagado).

## v10 SOLO retratos mejorados (21-12-2026, local, sin subir)
Christian pidió seguir mejorando retratos. Aldric veterano con expresiones
claramente distintas (neutral/firme/preocupado/sereno 512x512, alfa exacto
v9), tarjeta guardian 576x768, avatar HUD 128 y Lyra cuerpo entero
1086x1448 (alfa exacto). Sin teatro, sin Maelis inventada.
Cobertura 76/199. Preview preview/antes-despues-retratos-v10.png.
Paquete workspace/eldoria-calidad-superior-v10.zip, local, sin Unity.

## v11 SOLO retratos estilizados (21-12-2026, local, sin subir)
Christian eligió más estilizado tipo gran estudio móvil. Aldric neutral/firme/preocupado/sereno 512x512, tarjeta guardian 576x768, avatar HUD 128 y Lyra cuerpo entero 1086x1448: formas claras, color vibrante Ocaso turquesa/oro, legible en pequeño, mismo destino/encuadre y alfa exacto v10. Sin teatro, sin Maelis inventada. Cobertura 76/199. Preview preview/antes-despues-retratos-v11.png. Paquete workspace/eldoria-calidad-superior-v11.zip, local, sin Unity.

## v12 Vigilantes estilizado (21-12-2026, local, sin subir)
+7 destinos verificados en código de main (instalador 83/199), estilo v11
aprobado: Engendro etapa 15 `engendro-reference-v3` 1254x1254 (violeta
Brecha intacto), guardianes coraza/umbral/centinela/vigia etapas
5/10/20/25 (128x128, de bronce apagado a acero/oro/turquesa Ocaso, pose y
equipo de cada uno), patrulla corrupta 384x384 y estandarte del guardián
887x1774. Tamaño exacto y caja alfa/anclaje del original; silueta del
dibujo nuevo. Fuera: `engendro-portrait` (fallback oculto) y
equipo/habilidades/talentos (procedural en código, sin destino de
imagen). Detalle en AUDITORIA.md §11. Preview
`preview/antes-despues-v12.png` (destinos reales, no captura Unity).
Paquete `workspace/eldoria-calidad-superior-v12.zip`, local, sin Unity.

## v14 cierre 100% visible real (21-12-2026, local, sin subir)
Integración de las tres tandas v14 (ciudad 58, mundo 19, pantallas 33 =
110 manifiestos) deduplicando los 8 solapes ciudad/pantallas (arquera,
arquera_veterana, guante_guia, informes_encuentros, patio_de_instruccion,
world_rune, slate_resource, burgundy_action): +102 destinos únicos
(ciudad 52, mundo 19, pantallas 31), instalador 83 -> 185. Cobertura
reconciliada: denominador visible real único 185 (83 + 77 ledger
ciudad/mundo + 33 ledger pantallas - 8 solapes), cobertura 185/185 =
100%. El antiguo 83/199 queda superado: Bastión II-V están en main
(ArtTests/.../ValoriaCityPaint, runtime pese a la carpeta) y varios
visibles se contaban como tests/duplicados. Validado contra main
bfba7e5: destino+.meta 185/185; v14 tamaño/formato/alfa exactos
102/102 (arquera de ciudad por alfa exacto; otros 6 solapes de
pantallas). Resto del inventario (252): 30 fallback, 1 sin confirmar
(lion_crest) y 221 técnico/duplicado/sin carga; procedural en código
(equipo/habilidades/talentos) sin archivo destino. Preview combinada
antes/después de los 102: `preview/antes-despues-v14-combinada.jpg`
(destinos reales, no captura Unity). Paquete
`workspace/eldoria-calidad-superior-v14.zip`, local, sin compilar ni
capturar Unity (PC apagado), sin subir a GitHub ni fusionar a main.
Checklist Unity/beta en `README-v14-UNICO.md`; validación en
`VALIDACION-v14.txt`.
