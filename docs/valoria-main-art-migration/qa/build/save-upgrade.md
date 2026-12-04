# Certificación privada de una partida previa en WebGL

En el PC Windows autorizado, reutilizar el directorio del paquete WebGL ya verificado para el commit candidato. Requiere Python 3.11 o posterior, Playwright y Chromium/Chrome/Edge instalados, el puerto local 8198 libre y espacio temporal para el ZIP, el jugador extraído y dos perfiles. Obtener el commit y el SHA-256 del manifiesto del recibo de la fase WebGL. Conservar el ZIP de Actions ID 14041881312 del run 43428539668 en caché privada si está disponible. El test verifica tamaño y SHA-256 antes de extraerlo.

```powershell
python docs/valoria-main-art-migration/qa/build/certify_existing_save.py --package $paqueteWebGL --source $commitCandidato --manifest $sha256Manifiesto --out $directorioNuevo --archive $zipHistorico
```

El PC también conserva entregas privadas anteriores. La fase WebGL busca la del commit `4bc0b5535caaaacdea57b2fd098ef5315e885954`, run `46529020948`, intento 1. Con `--prior-package` comprueba el SHA-256 del manifiesto observado en ese run y el contenido de todos sus archivos antes de crear la partida. El recibo identifica qué versión histórica abrió realmente el navegador.

Si se omite `--archive`, el instrumento utiliza el acceso de lectura de `gh` en el PC para obtener el artefacto concreto. El directorio de resultados debe ser nuevo. El proceso abre cuatro sesiones en el origen local fijo, con reloj normal. La primera crea una partida, introduce el nombre y construye el aserradero en el original. Tras cerrar el navegador solo se copia el IndexedDB de ese origen. La segunda sesión comprueba la copia con el original, la tercera la recupera con la integración y completa una marcha de recolección, y la cuarta verifica la persistencia en la integración. La prueba compara identidad, nombre, Bastión, aserradero, madera, bosque y revisión. El recibo identifica ambos jugadores y el WASM realmente solicitado en cada sesión.

El navegador se limita al origen de loopback. El lanzador reserva un directorio temporal propio y lo elimina al salir. La descarga tiene un límite de cinco minutos y la prueba, veinte. Las evidencias de interacción y el recibo permanecen en el directorio privado de resultados. El único estado de éxito de la migración es `EXISTING_SAVE_UPGRADE_PASSED`. Un control que reutilice el original para ambos lados solo acredita repetibilidad del ensayo. El resultado no sustituye las pruebas en WebKit ni en iPhone físico.
