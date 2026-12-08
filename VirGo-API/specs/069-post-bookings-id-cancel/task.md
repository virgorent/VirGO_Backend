# Tareas — 069 POST /bookings/:id/cancel

| Campo | Valor |
|---|---|
| Módulo | `069-post-bookings-id-cancel` |
| Endpoint | `POST /api/v1/bookings/:id/cancel` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Fecha | 2026-11-05 |
| Grupo | Cancelar reservación |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.9 |
| Consumido por Móvil | PR #54 `BookingsApi` no declara cancelación; requiere coordinación |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T6901 | Resolver P-02 y confirmar la política de cancelación antes de especificar reembolso | Revisión humana | Equipo | Política aprobada y registrada | ⛔ P-02 abierta |
| T6902 | Implementar la transición de cancelación y liberación consistente de fecha sin emitir reembolso no aprobado | `000`, `010` | `dev-dotnet` | Pruebas de estado/propiedad/transición | ⏳ |
| T6903 | Probar repositorio, integración, seguridad y contrato; mantener el cálculo de reembolso bloqueado por T6901 | T6902 | `qa` + `seguridad` | CA-01 a CA-05; móvil coordinado si añade la operación | ⏳ |
| T6904 | PR, despliegue, humo y entrega del contrato a Móvil | T6903 | `devops-aws` + `arquitecto` | Humo por HTTPS; `check.md` completo | ⏳ |
