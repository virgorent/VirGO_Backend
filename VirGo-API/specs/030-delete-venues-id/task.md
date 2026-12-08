# Tareas — 030 DELETE /venues/:id

| Campo | Valor |
|---|---|
| Módulo | `030-delete-venues-id` |
| Endpoint | `DELETE /api/v1/venues/:id` |
| Versión | 1.0.0 |
| Estado | Implementado y verificado localmente; pendiente PR/CI |
| Fecha | 2026-11-05 |
| Grupo | Gestión de salones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.5 |
| Consumido por Móvil | `025-propietario-herramientas` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T3001 | Alinear catálogo con `status=deleted` y campo opcional `deletedAt` | Decisión de producto (resuelta) | `dev-dotnet` | `npm test` 82/82; export de esquema actualizado | ✅ |
| T3002 | Implementar baja lógica transaccional y guardia de reservas activas | T3001 | `dev-dotnet` | Mongo replica set e integración | ✅ |
| T3003 | Implementar despublicación separada en spec 029 | T3002 | `dev-dotnet` | `published → draft`; deleted no se restaura | ✅ |
| T3004 | Pruebas API, repositorio, caché y seguridad | T3002, T3003 | `qa` + `seguridad` | 2 integración + 2 Mongo replica set; suites API verdes | ✅ |
| T3005 | PR, despliegue, humo y entrega del contrato a Móvil | T3004 | `devops-aws` + `arquitecto` | Humo por HTTPS; `check.md` completo | ⏳ |
