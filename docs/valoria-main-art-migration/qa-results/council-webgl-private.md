# Paquete privado del Consejo y primera prueba de navegadores

La revisión de juego `0e648caac31f272e9b09b385839f847f3581a9ac` produjo un WebGL privado con Unity 6000.3.23f1. El trabajo 46251571201 tomó el kit de la PR #201 desde `8fd71672860fa44d2b691834a7a5216006b71ea5`. La captura y la reproducción de 119.870 consultas del terreno coincidieron en cuadrícula y rutas. El archivo de consultas tiene SHA-256 `013ebf8194be6974dbcadf27e3cf2ae43db7c7638e0e6cb22cfe838e037ed986`. El manifiesto del jugador tiene SHA-256 `28251bb3a96d52133b6c7534f768f0909045d549ac547c11731f2cfc1b0344f1`; el informe de empaquetado contiene 53.994 filas y tiene SHA-256 `fe43b63073c4083d7ccf5c8bce6c4a56eb4b23799bfaef31ebb5a70bbbfcc0d4`.

Chromium abrió la ciudad y el mundo y recuperó el guardado. En WebKit de escritorio, ambas sesiones registraron el error `Quota exceeded` y la prueba terminó incompleta. El recorrido ordinario alcanzó el aserradero de Bastión I y se detuvo al intentar pasar al mundo. El controlador pulsó (305, 760); Chromium sí abrió ese destino en (266, 760) con el mismo paquete y resolución. El recibo de evidencias tiene SHA-256 `025b1c66f42bfbfad071fffe45cd96ea0bf6df5df72ee5ce35eda1c794faa4a4`.

Para repetir estas observaciones se conserva en el PC la salida privada de Unity. El kit permite procesar esos mismos bytes y construir una entrega local con la deduplicación exacta de texturas y el transporte por fragmentos, conservando por separado las identidades de la compilación y de la entrega. Los controles, el guardado y los navegadores se volverán a probar con la misma entrega. Esta ejecución no acreditó Bastión V ni el iPhone físico. [Trabajo de Unity y recibos](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46251571201)

## Control histórico de reapertura

El archivo privado 14041881312 de la ejecución 43428539668 corresponde a a2e956e11bc837a081c3eab1eb05c8ff094f4e05. Su árbol Unity coincide con Main original. Se comprobó el SHA-256 del ZIP y cada archivo servido sobre loopback. Dos perfiles nuevos ejecutaron WebKit 26.5 en Linux con renderizado por software y entradas ordinarias en el mismo jugador.

| Cierre tras la última instantánea | Resultado al volver a abrir | Actividad observada |
|---|---|---|
| 2 segundos | El aserradero y los recursos se conservaron. La revisión fue 6 frente a 7 y reapareció la guía. | La comprobación estricta de recuperación falló. |
| 20 segundos | Se recuperaron revisión 7, nombre, aserradero y balance. | Selección de edificio en horizontal, dos viajes de ida y vuelta ciudad/mundo y alternancia de orientación. |

Cada sesión tuvo una sola navegación de documento, sin excepciones de página ni pérdida del contexto gráfico. En la consola se registraron excepciones de Unity y se conservaron en los recibos originales. La diferencia de persistencia se observó en dos sesiones y no permite deducir un tiempo mínimo seguro. Falta contrastarla con los jugadores exactos de Main reparado y de la integración. Estas mediciones corresponden al navegador de escritorio. La prueba física de iPhone queda pendiente.

El recibo de este control histórico tiene SHA-256 `2d07f7c2f733d345f28fb5fc6f7b1748ca6fc8a9c57c17b34f6f47c9a76589d9`.

## Prueba sobre la entrega privada exacta

La ejecución 46259971429 verificó de nuevo los siete archivos de la compilación Unity del Consejo y sus recibos. La entrega resultante midió 830.229.000 bytes frente a 1.511.695.023 bytes del paquete original. La deduplicación retiró 129 objetos de textura idénticos y verificó los 57.658 objetos conservados. El manifiesto de la entrega tiene SHA-256 `2dfab14f5fcdffdf33d2f766ec9851d783c22587fc15a8fdab65ec62d8fdce37`. La operación se ejecutó en el PC privado.

En Chromium y WebKit de escritorio, el jugador aceptó el nombre, entró y salió del mundo y recuperó la partida tras cerrar. Cada navegador registró dos sesiones, con una sola navegación del documento por sesión, cero excepciones de página y cero eventos de pérdida de contexto. La prueba ordinaria llegó a Bastión II desde una partida sin nombre y se detuvo en el objetivo `b2.build-barracks`, revisión 35, al intentar entrar en el mundo. Los hitos y las capturas llegan hasta II. El ZIP de las observaciones tiene SHA-256 `4f33c5cb6020f002f3f8026bc68ad78bc3d3e9a637889fd8c34d02ef34dc4bc3`. [Ejecución privada y evidencias](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46259971429)

## Continuación ordinaria desde Bastión II

La ejecución privada 46273369162 verificó los 36 archivos del intento anterior, abrió una copia de la partida ordinaria y comprobó el nombre, la revisión 35, la madera, la piedra y el cuartel antes de la primera entrada. El mismo jugador alcanzó Bastión III, entrenó 40 arqueros, derrotó al Engendro y reclutó a Lyra. La captura de la ficha de Lyra y la captura posterior muestran dos ventanas distintas. Tras cerrar la ficha, la notificación «LYRA NUEVA ALIADA» seguía ocupando la pantalla y las dos pulsaciones sobre Reino quedaron interceptadas. La captura final tiene SHA-256 `2b85931a5ad60c3e695685519b3833449fd3003a7c925555028a8f835de42364`. El archivo con los 48 miembros de la ejecución tiene SHA-256 `2a9301c24eea8201e1c1f09021dc39c6ac09480a4d279379c0b8a3b445d628a4`. [Partida y evidencias del jugador privado](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46273369162)

La ejecución 46280786892, intento 2, autenticó la copia cerrada del perfil, la entrega privada y los recibos anteriores. La primera observación al reabrir registró el objetivo `b3.complete`, 1.332 de piedra, 40 arqueros, 1.840 de madera y revisión 1.404. El último fotograma previo tenía 1.242 de madera y revisión 1.398. La comprobación estricta de reapertura detuvo el conductor antes de enviar entradas. Quedan pendientes el recorrido IV–V y la comprobación de la producción por tiempo transcurrido en esa reapertura. El ZIP de este intento tiene SHA-256 `bd4164074715d4f4cc029cad3e24e7abd0f3f1f374515a7fbb7e3643e7f66f2c`. [Observación de reapertura](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46280786892/attempts/2)
