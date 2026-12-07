# Verificación — 076 PATCH /bookings/:id/status

| Criterio | Evidencia | Estado |
|---|---|---|
| Confirmación y conflicto de fecha (in-memory) | `BookingStatusRepositoryTests` | ✅ |
| Cancelación/liberación exacta y refund (in-memory) | `BookingStatusRepositoryTests` | ✅ |
| Ruta publicada en OpenAPI | `MobileContractTests.OpenApiPublishesEveryEndpoint` | ✅ |
| Suite Release | Unitarias y contract OK; suite completa con bloqueo App Control intermitente | ⚠️ |
| Mongo transaction contra replica set | No disponible en este entorno | ⏳ |
