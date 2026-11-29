# Tareas — 102 Compresión de respuestas

| Campo | Valor |
|---|---|
| Módulo | `102-compresion-respuestas` |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T10201 | Registrar compresión Brotli y Gzip con exclusión de `/api/v1/auth` | — | `dev-dotnet` | Compila | ✅ |
| T10202 | Pruebas de integración CA-01 a CA-05 | T10201 | `qa` | `CompressionTests` | ✅ |
| T10203 | Prueba de humo CA-06 | T10201 | `qa` | `smoke.sh` | 🔄 (escrita; corre al desplegar) |
| T10204 | Registrar en `memoria.md` | T10202 | `arquitecto` | Entrada del día | ✅ |
