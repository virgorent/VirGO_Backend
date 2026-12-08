# Plan — 009 Crear reservacion

## Contrato

`POST /api/v1/bookings` con `Idempotency-Key` requerido.

```json
{"venueId":"uuid","date":"2027-05-15","hours":8,"quoteId":"uuid"}
```

Contrato cotejado con `BookingsApi`/`CreateBookingRequestDto` de PR #54: `venueId`, `date`, `hours`, `quoteId` opcional y header `Idempotency-Key`; no incluye `eventId` ni `deposit`. Si se omite el anticipo, la API calcula 30 % según ADR-03. El primer corte crea `pending_payment`; la confirmación, bloqueo de fecha, pagos y cancelación transaccional requieren sus propios specs. La consistencia de idempotencia se rige por `106-booking-idempotency-and-consistency`.
