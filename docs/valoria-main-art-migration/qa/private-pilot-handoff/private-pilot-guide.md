# Piloto privado #172 / #193 — plantilla no distribuible

Estado: PREPARACIÓN; no hay build exacta certificada ni lista aprobada. No incluir nombres, IDs, firmas, enlaces ni secretos en Git. La lista se guarda en el canal privado del propietario; el expediente guarda únicamente su digest y número de personas autorizadas. No usar la antigua guía de Pages.

## Preparación antes de cualquier invitación
1. Congelar el paquete exacto tras PR201 y PR198, comparar hashes y pruebas; no activar release-request.
2. En la sesión autorizada de Cloudflare, el responsable #172 prepara el mismo Worker y R2 privado, mantiene la última versión válida y verifica origen, bytes, identidad, revocación y acceso con los tres tokens de QA ya autorizados (válido, caducado, revocado). No usar tokens reales en pruebas. La prueba de acceso no acredita juego.
3. Recoger consentimiento expreso de las 2–3 personas autorizadas en el canal privado. Explicar seudónimo, finalidad (mejorar Eldoria), eventos de avance y bloqueos, acceso voluntario y posibilidad de retirar consentimiento/revocar el enlace. No registrar nombre o contacto en eventos. Si la persona no acepta la analítica del flujo firmado, no añadirla a CONSENTED_TESTER_IDS ni enviar invitación; ofrecer al propietario evaluar una vía separada sin medición solo si la autoriza. Informar de que un enlace personal puede ser reenviado: no autentica a la persona, no compartirlo, revocar si se pierde.
4. Verificar por prueba QA del mismo artefacto la negativa de consentimiento sin ingestión, recepción de evento real con source_sha correcto y feedback/diagnóstico, RLS sin lectura/inserción públicas, no service_role cliente. No medir personas por sesiones técnicas.
5. Tras art/función/guardado I–V y 30 min Safari físico y Android, presentar al titular identidad, digest y lista exacta por canal privado. Solo después de GO exacto activar request y enviar enlaces individuales. No ampliar si hay pérdida de progreso, reinicio o acceso incorrecto.

## Mensaje base (sin enlace; no enviar todavía)
Eldoria — prueba privada Bastión I–V. Abre tu enlace individual en el dispositivo acordado, sin instalar nada ni crear cuenta. No lo compartas. Juega como lo harías normalmente; si te bloqueas, anota la pantalla y la acción. No borres la partida. Cierra y vuelve a abrir una vez para comprobar el progreso. Puedes parar cuando quieras y pedir revocar tu acceso. Al terminar, envía el código privado de prueba y una breve opinión.

## Feedback (2 minutos, canal privado)
Código asignado, dispositivo/navegador, tiempo aproximado, Bastión alcanzado.
¿Entendiste qué hacer en cinco minutos? ¿Dónde te bloqueaste y qué esperabas?
¿Se congeló, reinició o perdió progreso? ¿Qué pasó antes y después de recargar?
Diversión 1–5, claridad visual 1–5; ¿volverías otro día y qué cambiarías primero?
No pedir nombre, teléfono, correo ni captura que exponga el enlace firmado.
