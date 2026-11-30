# Tareas — 104 Push notifications with FCM

| ID | Tarea | Responsable | Dependencias | Criterio |
|---|---|---|---|---|
| T10401 | Crear proyecto Firebase con la cuenta del equipo y confirmar `project_id` | Viry/equipo | — | Proyecto creado sin claves en Git |
| T10402 | Definir colección `pushDevices`, validador e índices | dev-dotnet | T10401 | Esquema validado y token único |
| T10403 | Implementar `POST /devices` y `DELETE /devices/{token}` | dev-dotnet | T10402 | CA-01, CA-02 |
| T10404 | Añadir jobs de push y deduplicación por evento/destinatario | dev-dotnet | `099`, T10403 | CA-03, CA-04, CA-05 |
| T10405 | Implementar cliente FCM HTTP v1 en Worker | devops-aws | T10401 | Stub tests, SSM y IAM documentados |
| T10406 | Configurar parámetro SSM SecureString y permisos mínimos | devops-aws | T10401, T10405 | Sin secreto en repo/logs |
| T10407 | Integrar token FCM, permiso y logout en Android | móvil | T10403 | Registro/borrado comprobados en API |
| T10408 | Ejecutar QA y actualizar `check.md`/`memoria.md` | qa | T10403-T10407 | Suite completa y evidencia |
