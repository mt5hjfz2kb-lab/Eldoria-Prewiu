# Escena de ciudad guardada por Unity

Unity 6000.3.23f1 abrió y guardó la ciudad de la candidata b68d3a47c79ff54bc07babad91a3893beb078658. El registro del editor confirma la sustitución de los ocho grupos de vegetación y la salida correcta de Unity. El trabajo de CI falló a continuación en el cotejo de los identificadores locales. El artefacto de diagnóstico conserva la escena original, la escena guardada y los metadatos de los recursos.

El cotejo posterior sobre esas dos escenas verificó 3.691 objetos existentes, 20 renderizadores retirados, 20 filtros retirados, las 88 referencias a mallas ambientales revisadas y los dos colliders conservados. Unity asignó el antiguo identificador 1998548340 al nuevo presentador visual del mismo Bastión. Se comprobaron el tipo anterior, el nuevo script, el propietario y cada referencia entrante. El identificador por sí solo no distingue los dos componentes. Seis pruebas con mutaciones intencionadas fueron rechazadas.

El archivo de diagnóstico carece de los cuerpos de los siete prefabs y el verificador de producto completo lo rechazó. La revisión de la escena guardada no acredita la compilación privada, la calidad artística ni el recorrido jugable.

[Trabajo 46207353356](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46207353356) · [Artefacto 15288858035](https://github.com/mt5hjfz2kb-lab/Eldoria-Prewiu/actions/runs/46207353356/artifacts/15288858035) · [Resultados del cotejo](scene-parity.json)
