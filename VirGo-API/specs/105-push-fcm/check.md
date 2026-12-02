# Check — 105 Notificaciones push con FCM

| Elemento | Evidencia | Estado |
|---|---|---|
| Spec aprobado | Revisión de Karasu, ccabrera-dev8 y Viry | Pendiente |
| Proyecto Firebase | Proyecto `virgo-b5c36`; cuenta de servicio `virgo-fcm-sender`; FCM HTTP v1 activo | Verificado |
| Tokens | Tests de alta, actualización, reasignación entre usuarios, borrado, ownership e idempotencia | Pendiente |
| Límites | Token 512, versión 20, máximo aproximado de 10 dispositivos y rate limit | Pendiente |
| Eventos | Tests de `quote.answered`, `quote.created` y `booking.created`, incluyendo creación del notice | Pendiente |
| Worker | FCM fake, reintentos, `UNREGISTERED` y DLQ | Pendiente |
| SSM/IAM | `/virgo/prod/Firebase/ServiceAccountJson` como `SecureString`; rol `Firebase Cloud Messaging API Admin`; validación FCM `validate_only` respondió 200 | Verificado |
| Móvil | Permiso Android 13+, login, restauración de sesión y logout | Pendiente |
| Seguridad | Gitleaks, payload mínimo y ausencia de secretos | Pendiente |
| Esquema | `python db/tools/check_schema.py` | Pendiente |
| CI | Build, unitarias, integración, seguridad y PR | Pendiente |
