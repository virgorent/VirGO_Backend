# Plan — 008 Crear cotizacion

## Contrato

`POST /api/v1/quotes`

```json
{"target":{"type":"venue","id":"uuid"},"eventType":"Boda","eventDate":"2027-05-15","guests":150,"message":"Solicito cotización."}
```

Contrato cotejado con `VirGO_Movil` `origin/feat/mvp-tres-roles` (PR #54), `QuotesApi` y `CreateQuoteRequestDto`: no se envían `eventId`, `clientName`, `target.name` ni `requestedServices`. El servidor resuelve `clientId`, `clientName`, el nombre del destino, `id` y fechas de persistencia; solo acepta el destino publicado que el contrato soporte. No hacer `eventId` obligatorio ni introducirlo en el request sin cambio coordinado en Móvil.
