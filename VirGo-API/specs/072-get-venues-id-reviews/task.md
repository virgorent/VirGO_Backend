# Tareas — 072 GET /venues/:id/reviews

| Campo | Valor |
|---|---|
| Módulo | `072-get-venues-id-reviews` |
| Endpoint | `GET /api/v1/venues/:id/reviews` |
| Versión | 1.0.0 |
| Estado | Aprobado por usuario (2026-12-07) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `006-detalle-salon`, `025-propietario-herramientas` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T7201 | Mapear lectura pública, DTO `{rating,count,data,page}` y `page/pageSize` contra `IReviewReader`/Venue | `000`, `010`, `103` | `dev-dotnet` | JSON contract mobile; default size 100 | ✅ `VenueReviewsController` |
| T7202 | Agregar integración: venue publicado/vacío/no visible, orden, reply, agregado y límites de página | T7201 | `qa` | CA-01 a CA-06 | ✅ `ReviewsTests` |
| T7203 | Revisar seguridad, schema y OpenAPI; validar que no se exponga `authorId` | T7202 | `seguridad` + `qa` | Integration + contract test en verde | ✅ `ReviewsTests`, `MobileContractTests` |
| T7204 | PR, release, humo HTTPS y entrega del contrato a Móvil | T7203 | `devops-aws` + `arquitecto` | PR aprobado; smoke HTTPS | ⏳ |
