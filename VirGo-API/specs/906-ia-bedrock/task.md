# Tareas — 906 Inteligencia artificial con Gemini

| Campo | Valor |
|---|---|
| Módulo | `906-ia-bedrock` |
| Versión | 0.2.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-12-02 |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |
| Constitución | v1.3.0 (propuesta) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T90601 | 🧑 Elegir Gemini gratuito, crear la clave y guardarla en SSM | — | Karasu | `/virgo/prod/Gemini/ApiKey` (SecureString) | ✅ |
| T90602 | Contratos, redactor, casos de uso, cliente de Gemini, contadores y `AiController` | T90601 | `dev-dotnet` | CA-01, CA-02, CA-04, CA-05 | ✅ |
| T90603 | Pruebas unitarias y de integración con proveedor falso | T90602 | `qa` | Suites en verde | ✅ |
| T90604 | 🧑 Tras el despliegue, crear `/virgo/prod/Assistant/Enabled = true` (con acuerdo) y hacer una prueba real | T90602 | Karasu | CA-03 | ⏳ |
| T90605 | Completar `check.md` y registrar en `memoria.md` | T90604 | `qa` | `check.md` sin ⏳ | ⏳ |

## Matriz de trazabilidad

| Requerimiento / Criterio | Tareas |
|---|---|
| RF-01, RF-02, RF-06, RF-07, HT-01, HT-02 | T90602 |
| RF-03 … RF-05, HT-03 | T90602, T90603 |
| RNF-01 … RNF-04 | T90601 · T90601 · T90602 · T90604 |
| CA-01 … CA-05 | T90603 · T90603 · T90604 · T90603 · T90603 |
