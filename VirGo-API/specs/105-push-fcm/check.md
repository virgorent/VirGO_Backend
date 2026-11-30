# Check — 105 Notificaciones push con FCM

| Elemento | Evidencia | Estado |
|---|---|---|
| Spec aprobado | Revisión de Karasu, ccabrera-dev8 y Viry | Pendiente |
| Proyecto Firebase | `project_id` y propietario de la cuenta de equipo | Pendiente |
| Tokens | Tests de alta, actualización, reasignación entre usuarios, borrado, ownership e idempotencia | Pendiente |
| Límites | Token 512, versión 20, máximo aproximado de 10 dispositivos y rate limit | Pendiente |
| Eventos | Tests de `quote.answered`, `quote.created` y `booking.created`, incluyendo creación del notice | Pendiente |
| Worker | FCM fake, reintentos, `UNREGISTERED` y DLQ | Pendiente |
| SSM/IAM | Parámetro SecureString y rol `Firebase Cloud Messaging API Admin` | Pendiente |
| Móvil | Permiso Android 13+, login, restauración de sesión y logout | Pendiente |
| Seguridad | Gitleaks, payload mínimo y ausencia de secretos | Pendiente |
| Esquema | `python db/tools/check_schema.py` | Pendiente |
| CI | Build, unitarias, integración, seguridad y PR | Pendiente |
