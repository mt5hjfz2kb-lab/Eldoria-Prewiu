# Recorrido ordinario del WebGL original hasta Bastión IV

La partida llegó a Bastión IV desde la introducción de nombre. Al pedir el juego una prioridad de desarrollo, el HUD visible permitió abrir el Bastión y leer el objetivo, pero ninguna de las tres elecciones respondió. La ruta jugable ordinaria IV–V quedó bloqueada en el original. Este informe sirve para contrastar la candidata y deja pendiente su propia ejecución.

## Identidad y condiciones

La fuente del jugador archivado es `a2e956e11bc837a081c3eab1eb05c8ff094f4e05`. Su árbol `Unity/` es `db625919f50f2489d2a7cf3c107789b1392f8e86`, idéntico al del Main de partida `d74f1a29d5472e9037d8534142768d4c13667ddd`. El ZIP del reproductor verificado tiene SHA-256 `6cd0be1f1894ac470302e84dd131b89f07360f399bb3ee078c669e3249c2957f`. Se ejecutó localmente en Chromium Linux con SwiftShader, DPR 1, reloj SystemClock a escala 1. Se usaron clics, rueda, arrastres, teclado y guardados ordinarios. Las dos caídas de Chromium al solicitar capturas exigieron reabrir el perfil y repetir la mejora a III desde el último estado persistido. El temporizador de II se recuperó al reabrir. Las repeticiones de este recorrido quedan separadas por revisión y estado.

[Jugador archivado y artefacto](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/43428539668/artifacts/14041881312) · [Inventario Play Mode del Main original](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46192543201) · [Introducción, primeros controles y persistencia](../main-webgl/README.md)

| Tramo | Interacción y resultado | Imagen del jugador |
|---|---|---|
| I | Desde Reino se abrió la mejora de 450 madera y 300 piedra. Las marchas a bosque y cantera y el combate contra el explorador abrieron el ascenso. | [Ficha I](21-bastion-panel.webp) |
| II | La mejora concluyó por reloj ordinario. Se construyó el cuartel, se entrenaron 20 arqueros y se preparó la formación. La victoria contra el Engendro desbloqueó el objetivo de alcanzar III. | [Llegada a II](37-bastion-ii.webp) · [Regreso de combate](69-engendro-defeated.webp) |
| III | Se construyó y mejoró el granero, se recolectó, se cazó dos veces y se completó la investigación de la Fisura. Se reclutó a Lyra y se abrieron sus pestañas. | [Diálogo de Lyra](99-lyra-dialogue.webp) |
| IV | Se mejoraron los tres edificios a IV. Se confirmó la marcha con Aldric, Lyra y 56 arqueros. La expedición a la cantera volvió con 700 de piedra. También se abrió el buzón y se reclamó el segundo tributo diario. | [Objetivo de desarrollo](114-council-objective-tablet.webp) |
| Intento de V | «Reino» y el edificio abrieron la misma ficha. «Elevar a Bastión V» conservó IV, prioridad vacía y ninguna obra. Se repitió tras reabrir el guardado, en vertical y horizontal. | [Ficha vertical](116-bastion-v-denied.webp) · [Ficha horizontal](120-landscape-council.webp) |
| Acelerador | En el aserradero se obtuvo un acelerador de un minuto. Al pulsar el centro histórico en 640 × 480, la obra conservó su plazo y el acelerador siguió disponible hasta acabar por reloj. | [Obra activa](135-working-sawmill-boost.webp) |

## Comprobación de los controles

La tablilla lateral mostraba «Elige el desarrollo de Valoria 0/1». El recorrido ensayó la entrada por el modelo, la medalla y el teclado. En una repetición a 640 × 480 se pulsaron individualmente las tres posiciones históricas. La lectura tras cada pulsación dio `b4.priority` con prioridad vacía. En 16 observaciones originales de Unity, los botones `council production`, `council defense` y `council civil` quedaron bajo el Canvas Royal con su raycaster desactivado. Las 48 mediciones dieron `effectiveInteractable=false`. Los accesos Royal a Exploradores y Vigilantes tuvieron el mismo resultado en sus 32 mediciones. Los tamaños efectivos del inventario se conservan en cada fila.

La lectura de 316 scripts de ejecución de Main localizó los dos emisores de `ChooseDevelopment` en la ficha Royal. El selector alternativo comprueba la existencia de la ficha; el presentador de producción desactiva la interacción del lienzo histórico. El bloqueo pertenece al Main de partida. Las pruebas por separado en estados preparados de V, los ensayos de ventanas de actividad y las capturas del donante deben identificarse como tales.

[Controles y vértices observados](native-controls.tsv) · [Emisores del selector](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/blob/d74f1a29d5472e9037d8534142768d4c13667ddd/Unity/Assets/Eldoria/UI/ValoriaRoyalHUDV2/Runtime/RoyalGoldV3BuildingScreens.cs#L51) · [Presentación de producción](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/blob/d74f1a29d5472e9037d8534142768d4c13667ddd/Unity/Assets/Eldoria/BreachWatch/Runtime/BreachWatchProductionPresentation.cs#L140)

Cada imagen WebP conserva sin pérdidas todos los píxeles RGB de la captura original. El manifiesto vincula el PNG, la telemetría de ese fotograma, su resolución, revisión, objetivo y reloj. Los 131 registros de comprobación de la traza 63–139 se contrastaron con sus JSON y con los PNG presentes. Se conserva la distinción entre las mediciones con imagen y las que sólo produjeron telemetría.

[Manifiesto de fotogramas](frames.json) · [Registro de revisiones y huellas](verified-steps.tsv)
