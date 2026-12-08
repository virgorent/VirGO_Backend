# Check — 105 Notificaciones push con FCM

| Elemento | Evidencia | Estado |
|---|---|---|
| Spec aprobado | Karasu, 2026-12-07 («sí, programa las notificaciones push») | Verificado |
| Proyecto Firebase | Proyecto `virgo-b5c36`; cuenta de servicio `virgo-fcm-sender`; FCM HTTP v1 activo | Verificado |
| Tokens | `PushTests` (integración): alta, idempotencia, reasignación entre usuarios, borrado propio y ajeno (204 sin borrar), 401 | Verificado |
| Límites | `PushTests`: token 513 → 400, vacío → 400, `ios` → 400, versión 21 → 400, máximo 10 dispositivos; rate limit global | Verificado |
| Eventos | Integración: `quote.created` (dueño), `quote.answered` (cliente), `push.send` de chat sin el texto, `booking.confirmed`/`booking.cancelled` (cliente). Unitarias: avisos idempotentes y push a cliente y dueño en `booking.created` | Verificado |
| Worker | Unitarias con FCM simulado: envío v1 con canal `virgo_avisos`, token de acceso en caché, firma RS256, `UNREGISTERED`/`INVALID_ARGUMENT` borran el dispositivo, falla temporal → reintento por la cola | Verificado |
| SSM/IAM | `/virgo/prod/Firebase/ServiceAccountJson` como `SecureString`; el worker ya lee `/virgo/prod/*` | Verificado |
| Móvil | Permiso Android 13+, registro al iniciar sesión, borrado al cerrar sesión | Pendiente (PR de Móvil) |
| Seguridad | Sin SDK de Google ni secretos en el repo; el token no se registra en logs ni va en la URL | Verificado |
| Esquema | `python db/tools/check_schema.py` → 23 colecciones, 0 diferencias; `npm test` de `VirGo-Database` 82/82 | Verificado |
| CI | Unit 178, Integration 324 (+3 omitidas sin Redis), Security 38, Contract 28, Database 106 (+1 omitida) | Verificado en local |
| Producción | Desplegar y crear la colección `devices` con sus índices; push real a un teléfono | Pendiente |
