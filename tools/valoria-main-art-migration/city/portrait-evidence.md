# Evidencia de los retratos urbanos

Copiar CityPortraitEvidence.cs al directorio Editor del checkout aislado de pruebas tanto para Main d74f1a29 como para el commit candidato exacto. Definir VALORIA_PORTRAIT_SHA con el SHA ejecutado, VALORIA_PORTRAIT_SAMPLE con el identificador del caso y VALORIA_PORTRAIT_EVIDENCE con un directorio nuevo por versión. El observador escucha únicamente cámaras reales de retrato y lee el render target del control. Usar la navegación normal, el mismo guardado, panel y resolución en ambas versiones.

| Caso solicitado | Evidencia |
|---|---|
| Bastión I, II, III, IV y V | Abrir su ventana en todos los niveles. Registrar el frame del control real y el RGBA aislado donde Main lo muestre. En V, Vigilia selecciona BastionOne cuando BastionTwo está desactivado y puede ocultar el retrato. Conservar ese comportamiento literal. Royal consulta primero el modelo individual V activo. |
| Aserradero y Cuartel, niveles 0–V | Capturar selección sin construcción, obra, finalización y cada mejora. Repetir tras cargar guardado. Vigilia consulta LeftBuilt/RightBuilt y oculta raíces inactivas. En Royal comprobar además march-main y upgrade-barracks por sus controles existentes. |
| Granero y Cantera | Cubrir antes y después del desbloqueo, obra, nivel I y cada mejora hasta V. Vigilia devuelve null para ambos por contrato. Royal puede mostrar el prefab canónico o la geometría V. Registrar exactamente lo observable en Main. |
| Cambio de ventana y reentrada | Con el mismo edificio seleccionado, cambiar de panel y volver. Repetir alternando Bastión, Cuartel y Aserradero. Comparar el número de cámaras de ambas escenas y comprobar que cada render target se libera al cerrar. |
| Imagen y geometría | Conservar por muestra el frame completo del juego, JSON y PNG crudo de cada control visible. Comparar dirección y aspecto, alfa, márgenes, encuadre, identidad del edificio y color con el recurso experimental. Las poses deliberadas sólo afectan el clon desechable. |
| Paridad | compare_portraits.py recibe directorios Main e integración, lista JSON de escenarios obligatorios, archivo de salida y SHA candidato. Comprueba presencia o ausencia, selección, rectángulos, raycast, capas, proyección, cámara y geometría visible. compare_focus.py compara los archivos city-focus.json del recorrido para acreditar cámara de juego, destino, colliders y puntos de encuadre. |

La lista de escenarios obligatorios proviene del inventario de pantallas y estados observados en la partida de Main. El informe nativo y la evaluación visual de las tres versiones son necesarios para aprobar. Un PNG vacío, una cámara sintética o una ejecución del comparador contra dos copias de Main no verifican el candidato.
