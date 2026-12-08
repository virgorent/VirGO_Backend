# Check — 009 Crear reservacion

| Evidencia | Estado |
|---|---|
| Creacion autenticada en integracion | ✅ |
| Folio atomico contra MongoDB | ⏳ |
| Idempotencia y concurrencia | ✅ `VerticalSliceTests` repite la clave secuencial y con `Task.WhenAll`; recibe un `id` y folio |
| Contrato móvil (sin `eventId`/`deposit`; header obligatorio) cotejado con PR #54 | ✅; detalle y scope compartido con spec 106 en `plan.md` |
| Humo HTTPS | ⏳ |
