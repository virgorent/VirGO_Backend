# Tareas — 074 POST /reviews

| Campo | Valor |
|---|---|
| Módulo | `074-post-reviews` |
| Endpoint | `POST /api/v1/reviews` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `019-compartir-calificar` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T7401 | Resolver P-01/110: estado y corte de fecha para booking elegible | Decisión de Producto | API + Producto | Política de elegibilidad aprobada | ⛔ P-01 abierta |
| T7402 | Implementar `POST /api/v1/reviews` con DTO móvil, ownership y actualización consistente de rating | T7401, `000`, `010`, `110` | `dev-dotnet` | 201, 403, 404, 409 y schema | ⏳ |
| T7403 | Pruebas de integración, concurrencia, seguridad y errores por campo | T7402 | `qa` + `seguridad` | CA-01 a CA-08 en verde | ⏳ |
| T7404 | PR, despliegue, humo HTTPS y entrega del contrato a Móvil | T7403 | `devops-aws` + `arquitecto` | `check.md` completo | ⏳ |
