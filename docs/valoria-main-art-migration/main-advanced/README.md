# Referencia de Main en Unity · Ciudad IV–V y mundo

Main original `d74f1a29d5472e9037d8534142768d4c13667ddd` en Play Mode de Unity 6000.3.23f1. Solicitud `0f531d37bcc65fe1c8ad88f978da075c1f0f9df7`, intento 1. [Ejecución 46192543201](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46192543201) · [ZIP original](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46192543201/artifacts/15283004391).

Se verificaron los 48 673 776 bytes del ZIP con SHA-256 `9af9e7776c44b4ce4283977a665fa0941507259c5671704f1a2a027626a0cfe5`. Para los 16 fotogramas se cotejaron PNG e inventario con el manifiesto y se comprobaron versión, escena, estado y número de fotograma. También se verificaron los hashes de los cuatro inventarios de enfoque. El manifiesto registra salida 0 y todas las muestras solicitadas.

| Capturas en 390×844 y 844×390 | Observación |
|---|---|
| Ciudad IV | Bastión, aserradero, cuartel y granero con esquinas de renderizadores registradas. Cantera a nivel cero y sin objetivo en escena. |
| Ciudad V | Los cinco edificios a nivel cinco tienen objetivo, renderizadores y colisionadores registrados. |
| Bastión IV antes de elegir prioridad | El controlador seleccionó Bastión mediante código. Las tres opciones de prioridad del Canvas Royal dependen de un Canvas deshabilitado en esta muestra. |
| Objetivo desplegado | Un clic por raycast abrió la tableta de capítulo del HUD. Se registró el estado desplegado y se volvió a pulsar el control. |
| Mundo, escalas 2, 1 y 0 | Cámara ortográfica con tamaños 36, 300 y 1404 respectivamente. Cada escala se activó mediante el controlador del juego. |
| Tres marchas | El gateway aceptó tres marchas configuradas en un perfil de prueba. Se recuperaron 25 puntos proyectados por ruta. Ninguna de esas tres rutas figura simultáneamente activa y habilitada en el inventario de ambas orientaciones. |

En las 16 muestras hubo una cámara activa, un Canvas activo y un raycaster activo. El inventario incluye controles de jerarquías inactivas. El recuento de controles efectivos de VIGILIA aplica filtros de jerarquía, componente e interactuabilidad; por sí solo no demuestra accesibilidad táctil. El editor registró una superficie de 640×480; los PNG proceden de objetivos de renderizado en las dos dimensiones indicadas.

**Acciones y alcance.** En el código original, `BreachWatchHud.SelectBuilding` delega en `host.Hud.SelectBuilding`. La acción de la ficha usa `host.Submit(snapshot.Building.Action)` cuando está habilitada. La ventana Royal con título «Consejo de Valoria» condiciona sus opciones a Bastión seleccionado, nivel ≥4 y prioridad pendiente, y utiliza `ChooseDevelopment`. La tableta del capítulo y los tres controles de prioridad son objetos distintos. Esta ejecución no prueba por toque la mejora del Bastión, el acceso independiente al Consejo, el destino individual de cada edificio ni las tres rutas visibles. Los perfiles precargados y el reloj de prueba tampoco constituyen el recorrido continuo desde el nombre hasta Bastión V. Queda pendiente la comparación con la integración y las pruebas en las plataformas solicitadas.

[Ciudad y objetivos](ciudad.jpg) y [mundo y marchas](mundo.jpg) son hojas de contacto reducidas de los PNG del ZIP. [Fotogramas, cámaras y hashes](frames.tsv) · [Objetivos de enfoque por edificio](buildings.tsv). Las tablas preservan los valores observados del inventario; los límites funcionales finales requieren ejecución sobre la candidata.
