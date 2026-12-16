# Recorrido por entradas ordinarias del jugador privado

El conductor usa el paquete WebGL que deja la fase de compilación. Verifica su manifiesto y cada archivo antes y después de la sesión, abre un único servidor en loopback y bloquea las peticiones externas. El perfil de Chromium queda en un directorio privado separado. Los reintentos usan el mismo perfil, origen y compilación. El bloqueo del sistema operativo se libera al terminar el proceso. Si el puerto lo ocupa otro servicio, la prueba termina sin desplazarlo.

En el directorio del kit de pruebas, con Playwright y un Chromium de escritorio disponible, se ejecuta:

```powershell
python webgl_journey.py --package $package --source $sha --private-state $state --output $evidence --port 8211
```

`$package` contiene el manifiesto privado y el directorio `player`. `$sha` es el commit completo de esta compilación. Para repetir sobre un guardado de la prueba, volver a usar sus mismos parámetros. El directorio de evidencias recoge las entradas y las capturas; el directorio de perfil permanece en el equipo. Se puede solicitar una parada parcial con `--stop sawmill`, `ii` o `iii`; `--stop iv` reproduce el diagnóstico histórico de Main.

El conductor introduce el nombre, resuelve los diálogos visibles, desplaza la cámara con gestos y pulsa edificios, nodos, controles de marcha y mejoras. Lee la telemetría ordinaria y los plazos de la partida. Los centros secundarios de capítulo III usan las posiciones y la orientación observadas en el [inventario original de Unity](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46192543201). Antes de ordenar una acción exige que el juego haya seleccionado el objetivo correcto. El entrenamiento de diez minutos y la investigación de veinte minutos transcurren con reloj SystemClock a escala 1. El resultado de la prueba depende del estado que devuelva el juego.

La salida 3 con `IV_PRIORITY_REQUIRES_REVIEW` señala que, tras pulsar la ficha y mostrar la tablilla en IV, el juego aún exige la prioridad. Debe cotejarse con la evidencia de Main y con los demás controles. La salida 4 identifica una parada parcial o una progresión diferente para revisión. Un error de bytes, reloj, estado, navegador o temporizador deja el recibo `INCOMPLETE`. El recorrido completo solicita una segunda tanda de 20 arqueros desde la ficha de reclutamiento ya abierta en II. Espera la terminación de ambas tandas. En IV pulsa la tablilla visible y selecciona Producción desde el panel. En V verifica las cuatro recompensas canónicas, la victoria sobre el Acechador y la mejora individual de los cuatro edificios hasta V. Los recursos y los plazos proceden de la partida. La concesión futura de capítulo V depende de Bastión VI.

La salida 0 exige `CONTINUOUS_I_V_REOPENED`. Este recibo requiere haber observado la introducción del nombre y cada cambio de Bastión sobre el mismo perfil. Después cierra el contexto persistente, vuelve a abrir Chromium y compara el nombre, las mejoras, las recompensas, la prioridad y el objetivo. Una partida sin el origen observado queda como `PARTIAL_V_REOPENED`.

Para comprobar por separado el defecto documentado en IV, se puede ejecutar el mismo comando con `--stop council --iv-profile-backup <copia-offline>`, un directorio de estado nuevo, otra salida y el puerto loopback original. La copia debe contener el directorio de perfil de Chromium (con `Default/IndexedDB`), archivado con Chromium cerrado. Se copian únicamente las bases de IndexedDB del origen. La prueba exige un guardado existente en IV sin prioridad y vuelve a abrir la copia después de escoger Producción. El recibo parcial `IV_SELECTOR_REOPENED` conserva `continuousJourneyVerified: false`.

## Bastión V en un estado preparado

La fase nativa avanzada puede cargar por separado una partida preparada. Con el ZIP auténtico de esa fase, la siguiente orden verifica la identidad del run, el commit, el estado V del juego, la correspondencia del fotograma y las dos imágenes en orientación vertical y horizontal.

```powershell
python check_prepared_v.py $archive $sha $run integration
```

El recibo conserva `continuousJourneyVerified: false`. Este caso mide la presentación al abrir la escena en V. La certificación de comportamientos de V exige las pruebas funcionales correspondientes. La prueba física de iPhone corresponde a la compilación privada final.
