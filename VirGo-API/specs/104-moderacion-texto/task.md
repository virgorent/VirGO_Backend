# Tareas — 104 Moderación de texto

| Campo | Valor |
|---|---|
| Módulo | `104-moderacion-texto` |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T10401 | `TextModeration` y lista embebida | — | `dev-dotnet` | `TextModerationTests` | ✅ |
| T10402 | Aplicar `Check` en los 14 campos del alcance | T10401 | `dev-dotnet` | `ModerationTests` | ✅ |
| T10403 | Pruebas CA-01 a CA-05 y suites completas | T10402 | `qa` | Salida de `dotnet test` | ✅ |
| T10404 | Registrar en `memoria.md` | T10403 | `arquitecto` | Entrada del día | ✅ |
