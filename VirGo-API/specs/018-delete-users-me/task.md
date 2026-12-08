# Tareas — 018 DELETE /users/me

| Campo | Valor |
|---|---|
| Módulo | `018-delete-users-me` |
| Endpoint | `DELETE /api/v1/users/me` |
| Versión | 1.1.0 |
| Estado | Aprobado por Karasu (2026-12-03): borrado definitivo |
| Fecha | 2026-12-03 |
| Grupo | Perfil de usuario |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.3 |
| Consumido por Móvil | `021-favoritos-perfil` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T1801 | Implementar `DELETE /api/v1/users/me` | Decisión del equipo | `dev-dotnet` | Prueba de integración: 204 (CA-01) | ✅ |
| T1802 | Pruebas de repositorio, integración y seguridad | T1801 | `qa` + `seguridad` | Todos los CA en verde | ✅ |
| T1803 | PR, despliegue, humo y entrega del contrato a Móvil | T1802 | `devops-aws` + `arquitecto` | Humo por HTTPS; `check.md` completo | ⛔ |
| T1804 | 🧑 Aprobar las reglas de borrado definitivo (P-01) | — | Karasu | Aprobación en `memoria.md` | ✅ |
| T1805 | Borrado definitivo: `IAccountEraser` en MongoDB y en memoria, 409 con reservas activas | T1804 | `dev-dotnet` | CA-01 … CA-08 | ✅ |
| T1806 | Humo en producción con una cuenta de prueba: borrar y volver a registrar el correo | T1805, despliegue | `qa` | CA-05 en producción | ⏳ |
| T1807 | Borrar fotos en S3 al eliminar la cuenta: `IMediaStorage.DeletePrefixAsync`, `DeleteAccountHandler` y permiso en `infra/template.yaml` (RF-07, v1.2.0 propuesta) | T1805 | `dev-dotnet` | CA-09 | ✅ |
