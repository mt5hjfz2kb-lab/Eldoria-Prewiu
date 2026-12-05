# Inicio de WebGL y acción bloqueada del edificio en Main

## Inicio, carga y fallo recuperable del jugador WebGL

Se operó en Chromium una copia local del paquete privado `integrated-mobile19-owner-qa`, con código Unity procedente de `a2e956e11bc837a081c3eab1eb05c8ff094f4e05`. El paquete aplica ajustes a la plantilla HTML/JS durante su preparación. Sus resultados se registran por separado de la plantilla conservada en Git. No se modificó la distribución. La captura se limita al lanzador web y a su transición inicial.

Se abrieron sesiones nuevas a escala CSS 1 en 390 × 844, 844 × 390 y 1600 × 900. En cada una se midieron el botón, el estado de carga, la barra de progreso y el aviso de error. Se pulsó «Entrar en Valoria», se retuvo la respuesta al manifiesto para observar la carga y se abortó esa petición para comprobar la recuperación. «Volver a cargar» volvió a la entrada con el aviso descartado. Este fallo fue inyectado deliberadamente. No mide el tiempo ni la frecuencia de fallos. El diagnóstico opcional estaba desactivado.

El control operable en la entrada y en el error es el mismo elemento DOM `#play`. Durante la carga inicial deja paso al texto de estado y al progreso, ambos informativos. En esta medición la tecla o el toque sobre la pantalla no se extrapolan a una prueba iPhone. Las coordenadas siguientes usan origen superior izquierdo, en píxeles CSS del viewport.

| Resolución | Entrar, x/y/ancho/alto en el paquete | Reintento, x/y/ancho/alto en el paquete |
|---|---|---|
| 390 × 844 | 27 / 402,41 / 336 / 54 | 27 / 374,41 / 336 / 54 |
| 844 × 390 | 429 / 84,89 / 347 / 54 | 429 / 56,39 / 347 / 54 |
| 1600 × 900 | 76 / 466,75 / 418 / 54 | 76 / 449,25 / 418 / 54 |

`shell-observations.json` conserva la transcripción mostrada, los rectángulos completos, el elemento que recibió la prueba de puntero central y los SHA-256 de los nueve PNG del paquete. `template-captures/shell-observations.json` contiene la repetición sobre los tres archivos de plantilla de Main, con la imagen ya incluida en el paquete. El árbol Git de `tools/valoria-reference-clean/web-shell` es idéntico en el Main original y Experimental, `951115ddb3ca76f01620c6a8236aeb65265639a0`. La imagen incluida en este paquete tiene SHA-256 `0a9b861a266f87dc8d8d44541f22d8ed5ea8e386a8b7ad4eec8955839b814768`. La plantilla indica explícitamente la conservación del progreso al fallar la conexión. La versión empaquetada muestra el detalle del error. Para la paridad de la candidata deberá compararse la misma ruta de empaquetado.

## Zona de interacción de una mejora bloqueada

En Main `d74f1a29d5472e9037d8534142768d4c13667ddd`, `BreachWatchHud.cs` líneas 747–767 añade al mismo rectángulo el Button, su ilustración y el receptor `BreachWatchUnavailableActionHint`. La imagen hija tiene el raycast desactivado. El receptor atiende el clic si existe el HUD y el botón está bloqueado. `ExplainUnavailableAction` toma el motivo de la acción canónica con un mensaje alternativo para operación en curso o indisponibilidad. `SetFeedback` lo conserva durante cuatro segundos de tiempo sin escalar. La lectura del código acredita esa ruta. Las capturas de estado por sí solas no acreditan que una pulsación real mostrase el mensaje.

`building-action.tsv` extrae la acción y la imagen que recibe el puntero para los 105 inventarios nativos, con la huella del JSON original, dimensiones de captura, coordenadas Unity y estado del Canvas y del raycaster. La acción aparece en jerarquía activa en seis muestras, con el Button bloqueado y la superficie receptora habilitada en todas ellas. Corresponden a las cuatro resoluciones de Bastión y las dos previas a elegir prioridad. En las otras 99 muestras el objeto estaba inactivo. En el Bastión 390 × 844 el rectángulo va de (228,02; 151,97) a (372,71; 197,47) según el inventario. El origen de esas coordenadas es inferior izquierdo. La futura prueba jugable debe pulsar una acción bloqueada, contrastar mensaje, duración y recursos, y comprobar que el botón habilitado sigue enviando exactamente una acción.

Fuentes de Unity: ejecuciones 46189973255 y 46192543201 de la PR #201. El ensayo de la candidata, sus capturas comparables y la prueba física continúan pendientes.

## Aviso Android de actualización

`EldoriaAndroidAutoUpdater.OnGUI` dibuja un diálogo IMGUI ajeno al inventario de `Canvas` o de `Selectable`. Su archivo tiene el mismo blob en Main y Experimental, `66663cc3999bcc21946dd29eedfdb1639328dfd4`. Según las líneas 206–302, en Android fuera del Editor una candidata presente habilita el aviso si ha terminado de descargarse, espera Wi-Fi o ha fallado. El aviso permanece oculto durante la descarga y después de descartarse. La tarjeta muestra su encabezado, título y explicación junto a dos botones. El principal vale «Instalar», «Usar datos móviles» o «Reintentar» según el estado. El segundo, «Ahora no», descarta el diálogo. En estado descargado solo un toque inicia el instalador del sistema. Las superficies de Android que piden permiso o confirman instalar las controla el sistema operativo.

`android-updater-layout.tsv` calcula la caja y los dos botones en las cuatro resoluciones indicadas a partir de `OnGUI` y su matriz de escala. Son dimensiones previstas por el código, sin captura Android de esta ejecución. En ambas ramas coincide la representación completa de este aviso. No se consultó ni modificó el canal de distribución y no se descargó ni instaló un APK.

## Otros estados fuera del árbol de Canvas

En 277 blobs C# de `Unity/Assets/Eldoria` de la base, excluyendo directorios Editor y Tests, cinco declaran `OnGUI`. El detalle está en `imgui-sources.tsv`. La escena integrada contiene `ValoriaReferenceCleanGameplay`, que muestra un cuadro de error del guardado o del reinicio si `LoadError` contiene texto. El cuadro tiene cero controles y rectángulo (20, 20, min(ancho–40, 600), 100). `ValoriaReferenceCleanInteraction` también está en la escena, pero `Awake` del host activa `gameplayOwnsInput`. Este valor suprime los tres botones de vista y zoom del prototipo. La escena no contiene los GUID de `ValoriaContentUpdate` ni `LayeredValoriaArtTest`. No se ha inducido un fallo de guardado ni se han contado pantallas de autoría como superficies jugables.

`RoyalGoldV3BuildingScreens` enlaza en código un botón histórico de clasificaciones a `rankings.Open()` (línea 128) y desactiva el objeto de ese botón en `Refresh` (línea 165). El componente de clasificación exige además `RankUnlocked` para abrir. La existencia de la clase y del dato de desbloqueo no acredita un acceso adicional en el jugador.

La configuración `Unity/ProjectSettings/EditorBuildSettings.asset` de Main habilita una sola escena, `Valoria_City_World_UI` (GUID `844fa996370938f43b54f155a88571f5`). `Bootstrap`, `Valoria` y `Frontier` aparecen deshabilitadas. Se distinguieron estos datos serializados de las superficies creadas dinámicamente por los presentadores de la escena activa.

En la entrada táctil de `RoyalButton`, solo el mismo identificador de puntero que inicia la pulsación puede completarla. La clase conserva un umbral de 12 píxeles y descarta el clic al comenzar el arrastre, al cancelar o al exceder el umbral. La salida del puntero sin arrastre no cancela por sí sola un toque completado. `Issue186ArtKit` oculta la mano y el halo cuando el objetivo está fuera de la vista, el `Selectable` no es interactuable o el primer manejador del raycast no corresponde exactamente al objetivo. Se cotejaron los blobs de esas dos clases y el receptor de la mejora bloqueada, idénticos entre Main y Experimental. Se trata de reglas funcionales del tutorial y del toque que la revisión de la candidata debe verificar también con un clic real y con arrastre.

## Pulsación real en la mejora bloqueada

Se reprodujo la interacción en Chromium con el jugador WebGL archivado a 390 × 844, guardado de prueba nuevo y reloj del juego normal. El toque en Reino (156, 760) seleccionó el Bastión. La pulsación en la acción bloqueada (299, 669) hizo aparecer el aviso y este desapareció al esperar. Los tres registros mantuvieron Bastión I, selección `bastion`, objetivo `b1.build-sawmill`, revisión 4, madera 230 y piedra 150. La caja de coste indicaba 450 de madera y 300 de piedra. `hint-player/{before,after,later}.{json,png}` vincula cada captura al estado observado. `aviso-bastion-webgl.png` reúne recortes de los originales. La espera solicitada fue de 4,8 segundos después de la captura intermedia; el ensayo no midió con precisión la duración del aviso.

Limitación visual reproducida en el jugador original: en el fotograma intermedio se lee «Completa los objetivos de», mientras que el texto canónico de `ExistingSliceBinding.cs:260` es «Completa los objetivos de Bastión I.». Este hallazgo pertenece a la referencia y se registró sin modificar el juego. Se conserva asimismo el error de consola en `hint-player/browser-errors.json`, sin atribuirle una causa a partir de esta traza.
