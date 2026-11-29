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
