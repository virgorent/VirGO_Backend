# Plan — 104 Push notifications with FCM

## 1. Diseño

1. Añadir la colección `pushDevices` con índice único por `token` y un índice por `userId`.
2. Añadir `POST /api/v1/devices` y `DELETE /api/v1/devices/{token}` en la API.
3. Crear contratos de job para `quote.answered`, `quote.created`, `booking.created` y `push.send`.
4. Reutilizar la creación de `notices`; publicar el job después de persistir el aviso y la operación de dominio.
5. Implementar el worker FCM HTTP v1 con OAuth2 usando la cuenta de servicio leída de SSM.
6. Eliminar tokens inválidos cuando FCM responda `UNREGISTERED`; tratar errores transitorios con el reintento de SQS.
7. En móvil, registrar el token después de login/restauración de sesión y eliminarlo antes de logout o al cerrar sesión.

## 2. Constitución y seguridad

| Regla | Cumplimiento |
|---|---|
| Rama y PR propios | `feat/104-push-fcm` para código; este branch solo contiene el contrato. |
| Sin secretos | Firebase se crea con la cuenta del equipo; credenciales solo en SSM SecureString. |
| Capas | API expone dispositivos; Application publica jobs; Worker integra FCM; Domain no conoce FCM. |
| Costo | FCM y SQS usan el alcance gratuito disponible; no se añade infraestructura persistente innecesaria. |
| Privacidad | Tokens ligados al usuario y borrado explícito; payload mínimo. |

## 3. Dependencias externas

- Viry crea el proyecto Firebase bajo la cuenta del equipo.
- Viry entrega `project_id`, nombre del parámetro SSM y configuración Android (`google-services.json`) por canal seguro.
- DevOps configura el parámetro SecureString y la política IAM sin subir la clave al repo.
- Móvil obtiene el `google-services.json` mediante el mecanismo seguro del repositorio, nunca desde el chat.

## 4. Verificación

- Pruebas de autorización e idempotencia de dispositivos.
- Pruebas de jobs: destinatarios, deduplicación, reintento y DLQ.
- Prueba con FCM fake/client stub; ninguna prueba requiere llamar a Firebase real.
- `dotnet restore`, build, suite completa, `check_schema.py`, Gitleaks y CI.
- Android: permiso API 33+, registro tras login, borrado en logout y deep link al recurso.
