# Check — 104 Push notifications with FCM

| Elemento | Evidencia | Estado |
|---|---|---|
| Spec aprobado | Revisión de Karasu, ccabrera-dev8 y Viry | Pendiente |
| Proyecto Firebase | `project_id` y propietario de la cuenta de equipo | Pendiente |
| Tokens | Tests de alta, actualización, borrado, ownership e idempotencia | Pendiente |
| Eventos | Tests de `quote.answered`, `quote.created` y `booking.created` | Pendiente |
| Worker | FCM fake, reintentos, `UNREGISTERED` y DLQ | Pendiente |
| SSM/IAM | Parámetro SecureString y permiso mínimo | Pendiente |
| Móvil | Permiso Android 13+, login, restauración de sesión y logout | Pendiente |
| Seguridad | Gitleaks, payload mínimo y ausencia de secretos | Pendiente |
| Esquema | `python db/tools/check_schema.py` | Pendiente |
| CI | Build, unitarias, integración, seguridad y PR | Pendiente |
