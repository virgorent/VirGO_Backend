# Tareas 106 — Idempotencia y consistencia de reservación

| ID | Tarea | Depende de | Verificación | Estado |
|---|---|---|---|---|
| T1061 | Confirmar schema actual booking index max 100 y topology del Mongo de test | 010 | schema check + evidencia topology | Pendiente |
| T1062 | Especificar equivalencia canonical de reintento y mapear campos persistidos | T1061 | revisión de diseño/contract tests | Pendiente |
| T1063 | Aplicar límite header 100 consistente en endpoint/handler | T1062 | unit 100/101 chars | Pendiente |
| T1064 | Implementar replay único y 409 para payload incompatible bajo concurrencia | T1063 | integración concurrencia + duplicate index | Pendiente |
| T1065 | Asegurar ownership quote/event y condiciones quote before booking | T1062 | tests negativos cross-user/state | Pendiente |
| T1066 | Hacer generación folio/booking y publicación de job tolerante a fallos/reintentos | T1064 | tests repositorio/worker | Pendiente |
| T1067 | Probar estado pending sin bloqueos y reserva confirmada sin duplicados | T1066 | integración venueDates | Pendiente |
| T1068 | Actualizar OpenAPI contract test, seguridad y check con evidencia | T1065–T1067 | suites CI y spec 009 actualizado | Pendiente |
