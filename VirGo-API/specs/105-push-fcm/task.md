# Tareas — 105 Notificaciones push con FCM

| Campo | Valor |
|---|---|
| Estado | Aprobado por Karasu (2026-12-07) |
| Versión | 0.2.0 |

**Estados:** ⏳ Pendiente · ✅ Hecha (con evidencia)

| ID | Tarea | Responsable | Dependencias | Criterio | Estado |
|---|---|---|---|---|---|
| T10501 | Crear proyecto Firebase con la cuenta del equipo y confirmar `project_id` | Viry/equipo | — | Proyecto creado sin claves en Git | ✅ `virgo-b5c36` |
| T10502 | Definir colección `devices`, `deviceId`, validador, límites e índices | dev-dotnet | T10501 | Esquema validado y token único | ✅ catálogo + `db/schema/devices.json` |
| T10503 | Implementar `POST /devices` y `DELETE /devices/{deviceId}` | dev-dotnet | T10502 | CA-01, CA-02, CA-03, CA-08 | ✅ |
| T10504 | Añadir jobs, notices y deduplicación por evento/destinatario (incluye RF-13 chat y RF-14 confirmar/cancelar reserva) | dev-dotnet | `099`, T10503 | CA-04, CA-05, CA-06 | ✅ |
| T10505 | Implementar cliente FCM HTTP v1 en Worker | devops-aws | T10501 | Stub tests, SSM y IAM documentados | ✅ |
| T10506 | Configurar parámetro SSM SecureString y rol `Firebase Cloud Messaging API Admin` | devops-aws | T10501, T10505 | Sin secreto en repo/logs | ✅ (ya existía) |
| T10507 | Integrar token FCM, permiso y logout en Android | móvil | T10503 | Registro/borrado comprobados en API | ⏳ PR de Móvil |
| T10508 | Desplegar, crear la colección `devices` en producción y probar un push real | devops-aws + qa | T10503-T10507 | Push recibido en un teléfono | ⏳ |
