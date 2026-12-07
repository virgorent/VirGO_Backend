# Tareas — 074 POST /reviews

| Campo | Valor |
|---|---|
| Módulo | `074-post-reviews` |
| Endpoint | `POST /api/v1/reviews` |
| Versión | 1.0.0 |
| Estado | Aprobado por usuario (2026-12-07) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `019-compartir-calificar` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T7401 | Implementar `POST /api/v1/reviews`: validar DTO/booking propio/venue/confirmado/fecha UTC y rating consistente | `000`, `010`, `067`, `072` | `dev-dotnet` | 201, 400, 403, 404, 409 y schema | ✅ `ReviewsController`, `CreateReviewHandler`, `IReviewRepository` |
| T7402 | Agregar unitarias y pruebas del repositorio en memoria para elegibilidad, unicidad y cálculo de rating | T7401 | `dev-dotnet` + `qa` | Una reseña y un incremento por autor/venue | ✅ `ReviewHandlerTests`, `ReviewsTests` |
| T7403 | Pruebas de integración, concurrencia, seguridad, errores por campo y OpenAPI | T7401, T7402 | `qa` + `seguridad` | CA-01 a CA-08 en verde | ✅ `ReviewsTests`, `MobileContractTests` |
| T7404 | PR, despliegue, humo HTTPS y entrega del contrato a Móvil | T7403 | `devops-aws` + `arquitecto` | `check.md` completo | ⏳ |
| T7405 | Probar transacción de `MongoReviewRepository` y validador `reviews` con replica-set/Testcontainers antes de release | T7402 | `qa` + `devops-aws` | Inserción/replay concurrente y aggregate dentro de transacción | ⛔ Bloqueado: no hay fixture Mongo/Testcontainers disponible localmente |
