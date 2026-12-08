# 106 — Idempotencia y consistencia al crear reservación

| Campo | Valor |
|---|---|
| Estado | Borrador; listo para revisión de contrato |
| Operación | Modifica `POST /api/v1/bookings` existente |
| Dependencias | `000`, `009`, `010`, `900`, `901`; disponibilidad `031` |

## Necesidad
Evitar reservas duplicadas y estados incoherentes bajo reintentos, concurrencia o fallo entre quote y booking. La app crea la reserva con `Idempotency-Key`; MongoDB ya define índice único parcial por `clientId + idempotencyKey`, counters y venueDates. No se crea otra ruta.

## HTTP y contrato
`POST /api/v1/bookings`; JWT con role `client`; JSON `application/json`; header requerido `Idempotency-Key`, 1–100 caracteres visibles, no whitespace; parámetros de ruta/query ninguno.

Request DTO existente `CreateBookingRequest`: `quoteId?: uuid`, `eventId?: uuid`, `venueId: uuid`, `date: string yyyy-MM-dd`, `hours: integer >=1 y >= price.minHours`, `deposit?: decimal MXN >=0`. El target debe ser venue publicado. Fecha no puede estar pasada. Con quote, debe pertenecer al cliente, estar answered, apuntar al venue y fecha exactos, tener response y no estar expirado según `validUntil`; eventId debe ser propiedad/acceso comprobado.

```json
{"quoteId":"aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa","eventId":"bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb","venueId":"cccccccc-cccc-4ccc-8ccc-cccccccccccc","date":"2027-05-15","hours":8,"deposit":30000.00}
```

Response `201 BookingResponse` primer alta; replay equivalente `200 BookingResponse`. Incluye `id,folio,clientName,quoteId,eventId,venueId,venueName,date,hours,total,deposit,payments,cancellation,status,createdAt,updatedAt`; nunca clientId/idempotency key. Ejemplo: `{"id":"...","folio":"VG-2027-0001","status":"pending_payment","total":60000.00,"deposit":18000.00,"payments":[],"date":"2027-05-15"}` (solo fragmento ilustrativo; response completa sigue BookingResponse).

Errores: 400 inválido/clave; 401 no autenticado; 403 rol; 404 destino/quote no visible; 409 clave reusada con contenido distinto, quote ya consumida, fecha ocupada/concurrencia; 500 Problem Details sin datos sensibles. Toda respuesta error RFC9457 con `traceId`.

## Comportamiento, seguridad, persistencia
La clave se guarda exactamente con máximo 100 alineado con `db/schema/bookings.json`; mismo cliente + clave + canonical request devuelve original, diferente request produce 409. Hash/fingerprint interno no altera schema: usar comparación de campos del Booking persistido. Atomicidad debe proteger el uso de quote (si aplica), folio y booking. Confirmar almacenamiento de pending sin venueDates; reservar venueDates solo al confirmar pago según comportamiento vigente, con operación atómica/compensación idempotente. MongoDB M0 puede carecer de transacciones multi-documento si no replica set: preferir update condicional + outbox/recovery idempotente; no afirmar transacción si deployment no la soporta. `counters` usa incremento atómico; folio año UTC.

Colecciones: `bookings`, `counters`, `quotes`, `venues`, `events`, `venueDates`. Services: BookingHandler, repositories, availability, IClock, job publisher. Índice de idempotencia y schema son gestionados por VirGo-Database; no tocar DDL desde API. Owner y otros usuarios no pueden crear booking como client.

## Criterios de aceptación
1. Reintento idéntico concurrente produce un único documento y mismo folio/response.
2. Misma clave con venue/date/quote/hours/deposit distintos devuelve 409 sin mutar booking original.
3. Clave de 100 chars aceptada; 101 rechazada; schema valida el doc resultante.
4. Quote ajena/no respondida/expirada/otro venue/fecha falla sin alterar estados.
5. No se bloquea fecha por pending_payment; transición confirmada ocupa fecha única.
6. Folio único y orden year UTC; error entre escritura y job no duplica ni expone dos recursos.
7. Solicitudes ajenas/inaccesibles no filtran existencia.
8. Todas las fallas son RFC9457 con traceId donde proceda.

## Pruebas y no-alcance
Unitarias: fingerprint, clave, cálculos y transiciones. Integración WebApplicationFactory: replay secuencial/concurrente, quote y fallo de persistencia, schema. Security: role, ownership, 100/101 chars y cross-user. Contract: OpenAPI request/response/header/status. Mutation: dominio/application. Smoke HTTPS después de deploy.

No define pagos reales, tarifa/porcentaje de cancelación, policy tax, ni nueva entidad de reserva. Decisión de infraestructura sobre transacción debe resolverse con evidencia de Atlas antes de plan approval.
