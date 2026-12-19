# Eldoria — Calidad superior (solo arte)

Petición: coger el juego tal cual, quitar los gráficos y poner gráficos de calidad
superior, manteniendo todo como está excepto el arte.

## Qué es esto
- Inventario completo de assets gráficos de `main`: `inventario-assets-main.txt` (437 imágenes).
- `ArteSuperior/`: arte nuevo de la dirección aprobada (Bastión I humilde, mundo Región 1, iconos).
- Instalador Unity: `Assets/EldoriaCalidadSuperior/Editor/InstalarCalidadSuperior.cs`.
  Menú **Eldoria > Calidad Superior > Instalar arte**: sobrescribe cada imagen en su
  misma ruta y nombre, conservando su `.meta` (GUID, pivote e importación intactos),
  con copia `.bak` del original. No toca código, escenas, pantallas, posiciones ni sistemas.

## Estado honesto
- El mecanismo de sustitución está listo y es seguro (mismo GUID = todas las referencias siguen).
- El mapa inicial cubre las imágenes clave (mundo Región 1, Bastión); extenderlo al resto
  del inventario es añadir filas al mapa con su arte superior correspondiente, sin tocar nada más.
- Sin compilar ni capturar hasta que vuelva el PC/runner. Al importar: comparar antes/después
  misma partida y resolución, pantalla a pantalla y mundo.
- Rama separada `art/calidad-superior`, sin fusionar a main, sin publicar, sin pago.
