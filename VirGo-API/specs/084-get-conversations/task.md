# Tareas — 084 GET /conversations

| Campo | Valor |
|---|---|
| Módulo | `084-get-conversations` |
| Endpoint | `GET /api/v1/conversations` |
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
| T8401 | Implementar `GET /api/v1/conversations` | `000`, `010` | `dev-dotnet` | Prueba de integración: 200 (CA-01) | ✅ |
| T8402 | Pruebas de repositorio, integración y seguridad | T8401 | `qa` + `seguridad` | Todos los CA en verde | ✅ |
| T8403 | PR, despliegue, humo y entrega del contrato a Móvil | T8402 | `devops-aws` + `arquitecto` | Humo por HTTPS; `check.md` completo | ⏳ |
