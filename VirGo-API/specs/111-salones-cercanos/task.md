# Tareas — 111 Salones cercanos a la ubicación del usuario

| Campo | Valor |
|---|---|
| Módulo | `111-salones-cercanos` |
| Estado | Aprobado por Karasu (2026-12-02) |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

| ID | Tarea | Verificación | Estado |
|---|---|---|---|
| T11101 | Coordenadas en `Venue` y lectura de `location` en MongoDB y memoria | Compila; detalle trae `location` | ✅ |
| T11102 | `ListNearbyAsync` con `$geoNear` y Haversine | `NearbyVenuesTests` | ✅ |
| T11103 | Parámetros y validación en `GET /venues`; `location` y `distanceKm` | CA-01 a CA-05 | ✅ |
| T11104 | Pruebas y suites completas | Salida de `dotnet test` | ✅ |
| T11105 | Humo en producción tras desplegar (CA-06) | `curl` con un punto de Querétaro | ⏳ |
