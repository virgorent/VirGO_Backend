# Tareas — 088 POST /conversations/:id/messages

| Campo | Valor |
|---|---|
| Módulo | `088-post-conversations-id-messages` |
| Endpoint | `POST /api/v1/conversations/:id/messages` |
| Versión | 1.0.0 |
| Estado | En implementación (pedida por Karasu, 2026-12-03) |
| Fecha | 2026-11-05 |
| Grupo | Mensajes |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.13 |
| Consumido por Móvil | `020-comunicacion`, `024-propietario-solicitudes`, `028-proveedor-solicitudes` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T8801 | Implementar `POST /api/v1/conversations/:id/messages` | `000`, `010` | `dev-dotnet` | Prueba de integración: 201 (CA-01) | ✅ |
| T8802 | Pruebas de repositorio, integración y seguridad | T8801 | `qa` + `seguridad` | Todos los CA en verde | ✅ |
| T8803 | PR, despliegue, humo y entrega del contrato a Móvil | T8802 | `devops-aws` + `arquitecto` | Humo por HTTPS; `check.md` completo | ⏳ |
