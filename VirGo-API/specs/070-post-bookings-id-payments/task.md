# Tareas — 070 POST /bookings/:id/payments

| Campo | Valor |
|---|---|
| Módulo | `070-post-bookings-id-payments` |
| Endpoint | `POST /api/v1/bookings/:id/payments` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Fecha | 2026-11-05 |
| Grupo | Pagos de reservación |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.9 |
| Consumido por Móvil | PR #54 `BookingsApi` no declara esta ruta; evento usa `PATCH /events/:id` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T7001 | Mantener explícito el alcance manual/sandbox y distinguir ledger de reservación de `externalPayments` del evento | `107`, PR #54 | `arquitecto` | Contratos y CA-05 cotejados | ⏳ |
| T7002 | Implementar registro idempotente sin presentar el estado del cliente como cobro confirmado | T7001, `000`, `010` | `dev-dotnet` | Prueba de integración: registro y replay | ⏳ |
| T7003 | Pruebas de repositorio, integración y seguridad | T7002 | `qa` + `seguridad` | Todos los CA en verde | ⏳ |
| T7004 | PR, despliegue, humo y entrega del contrato a Móvil | T7003 | `devops-aws` + `arquitecto` | Humo por HTTPS; `check.md` completo | ⏳ |
