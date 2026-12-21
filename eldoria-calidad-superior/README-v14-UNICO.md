# Eldoria — Calidad Superior v14 (100% visible real, paquete para Unity)

## Qué es
Tu juego tal cual está en main (`bfba7e5`), quitando solo los gráficos y
poniendo arte superior estilizado tipo gran estudio móvil, identidad
Ocaso (turquesa/oro). Sistemas, progresión Bastión I–X, pantallas
independientes, posiciones, iconos, Mundo jugable, minijuego de
Vigilantes y partidas guardadas intactos.

**Cobertura final exacta: 185/185 destinos visibles reales únicos
(100%).** Son los 83 de v13 más 102 nuevos v14 (ciudad 52, mundo 19,
pantallas 31). Los manifiestos de las tres tandas sumaban 58+19+33=110
con 8 solapes ciudad/pantallas, deduplicados a 102; ninguno solapa con
los 83 previos. El denominador ya no es 199: los ledgers de
ciudad+mundo (77 pendientes) y pantallas (33) se solapan en 8, y
83+77+33-8=185. Del inventario de 437 imágenes de `Assets/Eldoria`,
las otras 252 no se pintan como principal: 30 fallback, 1 sin confirmar
(`lion_crest`) y 221 técnico/datos, duplicado, test o sin carga runtime.
Detalle en `VALIDACION-v14.txt`, `AUDITORIA.md` §12 y los tres ledgers.

## Validación hecha sin PC (contra originales de main)
- Destino y `.meta` en main: 185/185 (el `.meta` se conserva: mismo
  GUID, pivote e importación).
- Nuevos v14: tamaño y formato exactos 102/102; alfa exacto píxel a
  píxel o sin-alfa como el original 102/102.
- Previos: tamaño exacto 78/83 (5 iconos iniciales a 140x143 frente a
  288/256 del original; verificar nitidez en Unity).
- Solapes: arquera/veterana de la tanda ciudad (alfa exacto), los otros
  6 de pantallas. Bastión II–V y `bastion_i_hd` sí están en main.
- Mundo: pigmento/máscaras solo regrado puntual alineado con alfa
  exacto y geografía intacta; exceso violeta de la Brecha conservado.
- Instalador idempotente con copia `.antes-calidad-superior.bak` solo
  la primera vez y menú de restauración. Informe en
  `calidad-superior-validacion.txt` / `-instalacion.txt`.
- Preview antes/después de los 102 destinos reales (no captura Unity):
  `preview/antes-despues-v14-combinada.jpg`.

## Checklist importación Unity (cuando vuelva el PC)
1. Rama limpia desde main; no trabajar sobre main. Unity 6000.3.23f1 URP.
2. Copiar `ArteSuperior/` a la raíz del proyecto Unity (junto a
   `Assets/`) y `Assets/EldoriaCalidadSuperior/` dentro de `Assets/`.
3. Esperar importación sin errores de consola.
4. Menú **Eldoria > Calidad Superior > 1 Validar**: listas 185, errores 0.
   Si hay errores, parar y leer el informe.
5. Capturas ANTES (lista abajo) con partida y resolución fijas.
6. Menú **2 Instalar arte**: sustituidas 185, errores 0. Reimportación
   sin referencias rotas (GUID conservados).
7. Actualizar sha256/bytes de `issue186_manifest.json` con los valores
   de `VALIDACION-v14.txt` (o aceptar el fallo de la auditoría editor
   Issue186; el juego no se rompe).
8. Capturas DESPUÉS, mismas pantallas/partida/resolución/cámara.
   Revisar en especial: Bastión I–V en ciudad y Mundo (¿se ve
   `bastion_5` o lo tapa el modelo 3D?), río/Brecha/niebla del Mundo,
   atlas de héroes (recortes), packs sin números horneados, mano del
   tutorial señalando el botón, `mail-card` tras la capa BreachWatch,
   `lion_crest` (¿se pinta en algún sitio?) y nitidez de los 5 iconos.
9. Smoke test completo. Si algo falla: menú **3 Restaurar originales**.
10. Solo con aprobación visual de Christian se fusiona/publica.

## Capturas antes/después (misma resolución, p. ej. 1080×2400)
Ciudad Bastión I–V · detalle edificio · entrenamiento (patio/arquera) ·
misiones · héroes (salón, retratos, equipo/habilidades/talentos) ·
correo (vacío, lista, informes) · marcha · Vigilantes (etapas,
guardián) · scout · tesoros (calendario, ceremonia, packs) · Mundo
Región 1 (cerca y lejos, río, Brecha, nodos) · diálogo Aldric ·
Arcón/inventario · pantalla de nombre · tutorial.

## Smoke test Bastión I–V
- I: abrir ciudad, tocar Bastión y Aserradero, objetivo, salir al
  Mundo, recolectar, volver, reparar, guardar y reabrir.
- II: Cuartel, entrenar Arqueros, marcha, combate Corrupto/Engendro,
  heridos sin muertes, Vigilantes desbloqueado y una etapa.
- III: Granero, caza, fisura, Lyra se une, Manuscrito en Arcón.
- IV: elegir prioridad del reino y ver consecuencia.
- V: Cantera, producir y gastar piedra; distritos Bastión V.
- Pantallas: correo, héroes, ejército, misiones, inventario, tesoros,
  scout, ajustes, nombre, tutorial. Cada una independiente, sin fondo
  de ciudad.
- Mundo: pan/zoom, nodos, distancia/tiempo, marcha ida y vuelta,
  Brecha y río legibles, terreno sin costuras ni manchas de luz falsas.
- Guardado: cerrar y reabrir en cada Bastión; recursos, tropas y
  progreso persisten.

## Plan beta (tras aprobación del arte)
1. Aprobación visual antes/después por Christian en Unity/móvil.
2. Congelar arte v14; resolver solo bloqueos (lion_crest si se pinta,
   iconos si se ven borrosos, manifiesto Issue186).
3. Build Android/WebGL desde rama, QA recorrido I–V y rendimiento en
   móvil real.
4. Beta cerrada pequeña, telemetría de bloqueos, corrección sin tocar
   sistemas.
5. Solo después, fusión a main y publicación.

## Pendientes / imposibles honestos
- Sin compilar ni capturar en Unity/móvil hasta que vuelva el PC: el
  100% es de destinos visibles sustituidos y validados contra main, no
  de pantallas verificadas jugando.
- Procedural en código sin archivo destino (equipo/habilidades/
  talentos, ranking, placas BreachWatch): imposible por sustitución;
  solo editando presentación en código, decisión aparte.
- `lion_crest` sin confirmar; fallback (30) y sin-carga/técnico (221)
  fuera a propósito: sustituirlos no cambia lo que se ve.
- Máscaras de datos de Región 1 no repintadas (moverían río/Brecha);
  solo regrado alineado donde el ledger lo permite.
- Nada subido a GitHub ni fusionado a main; binarios en este zip v14.
