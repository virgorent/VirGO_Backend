# Tareas — 105 Notificaciones push con FCM

| ID | Tarea | Responsable | Dependencias | Criterio |
|---|---|---|---|---|
| T10501 | Crear proyecto Firebase con la cuenta del equipo y confirmar `project_id` | Viry/equipo | — | Proyecto creado sin claves en Git |
| T10502 | Definir colección `pushDevices`, `deviceId`, validador, límites e índices | dev-dotnet | T10501 | Esquema validado y token único |
| T10503 | Implementar `POST /devices` y `DELETE /devices/{deviceId}` | dev-dotnet | T10502 | CA-01, CA-02, CA-03, CA-08 |
| T10504 | Añadir jobs, notices y deduplicación por evento/destinatario | dev-dotnet | `099`, T10503 | CA-04, CA-05, CA-06 |
| T10505 | Implementar cliente FCM HTTP v1 en Worker | devops-aws | T10501 | Stub tests, SSM y IAM documentados |
| T10506 | Configurar parámetro SSM SecureString y rol `Firebase Cloud Messaging API Admin` | devops-aws | T10501, T10505 | Sin secreto en repo/logs |
| T10507 | Integrar token FCM, permiso y logout en Android | móvil | T10503 | Registro/borrado comprobados en API |
| T10508 | Ejecutar QA y actualizar `check.md`/`memoria.md` | qa | T10503-T10507 | Suite completa y evidencia |
