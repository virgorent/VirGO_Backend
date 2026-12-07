# Tareas — 072 GET /venues/:id/reviews

| Campo | Valor |
|---|---|
| Módulo | `072-get-venues-id-reviews` |
| Endpoint | `GET /api/v1/venues/:id/reviews` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `006-detalle-salon`, `025-propietario-herramientas` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T7201 | Mapear lectura pública y DTO `{rating,count,data}` contra `IReviewReader`/Venue | `000`, `010` | `dev-dotnet` | JSON contract mobile | ⏳ |
| T7202 | Agregar integración: venue publicado/vacío/no visible, orden, reply y agregados | T7201 | `qa` | CA-01 a CA-05 | ⏳ |
| T7203 | Revisar seguridad y schema; PR, despliegue y humo HTTPS | T7202 | `seguridad` + `devops-aws` | Sin `authorId`; `check.md` completo | ⏳ |
