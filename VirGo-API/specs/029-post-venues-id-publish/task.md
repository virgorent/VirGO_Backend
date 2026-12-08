# Tareas — 029 POST /venues/:id/publish

| Campo | Valor |
|---|---|
| Módulo | `029-post-venues-id-publish` |
| Endpoint | `POST /api/v1/venues/:id/publish`, `POST /api/v1/venues/:id/unpublish` |
| Versión | 1.0.0 |
| Estado | Implementado y verificado localmente; pendiente PR/CI |
| Fecha | 2026-11-05 |
| Grupo | Gestión de salones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.5 |
| Consumido por Móvil | `022-propietario-registrar-salon` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T2901 | Implementar publicación y despublicación del salón | Reglas producto | `dev-dotnet` | `VenueLifecycleTests`, `MongoVenueLifecycleReplicaSetTests` | ✅ |
| T2902 | Pruebas de repositorio, integración y seguridad | T2901 | `qa` + `seguridad` | API suite Release en verde | ✅ |
| T2903 | PR, despliegue, humo y entrega del contrato a Móvil | T2902 | `devops-aws` + `arquitecto` | Humo por HTTPS; `check.md` completo | ⏳ |
