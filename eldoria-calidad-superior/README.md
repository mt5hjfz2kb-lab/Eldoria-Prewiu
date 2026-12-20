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
