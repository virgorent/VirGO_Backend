# Tareas — 075 POST /reviews/:id/reply

| Campo | Valor |
|---|---|
| Módulo | `075-post-reviews-id-reply` |
| Endpoint | `POST /api/v1/reviews/:id/reply` |
| Versión | 1.0.0 |
| Estado | Aprobado por usuario (2026-12-07) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `025-propietario-herramientas`, `029-proveedor-resenas-estadisticas` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T7501 | Implementar reply create/replace y validar owner/provider contra target type y propiedad | `000`, `010`, `072` | `dev-dotnet` | 200 ReviewDto; ajeno 403/404 | ✅ `ReviewsController`, `ReplyReviewHandler` |
| T7502 | Pruebas de integración, roles, propiedad, longitud, reemplazo y OpenAPI | T7501 | `qa` + `seguridad` | CA-01 a CA-06 en verde | ✅ `ReviewsTests`, `ReviewHandlerTests`, `MobileContractTests` |
| T7503 | PR, despliegue, humo HTTPS y entrega del contrato a Móvil | T7502 | `devops-aws` + `arquitecto` | `check.md` completo | ⏳ |
| T7504 | Verificar el `reply` Mongo de `ReviewRepository` contra validador estricto | T7501 | `qa` | Upsert de subdocumento confirmado en replica set | ⛔ Bloqueado junto con T7405: fixture Mongo no disponible |
