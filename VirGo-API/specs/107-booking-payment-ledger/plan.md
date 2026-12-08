# Plan 107 — Ledger sandbox de pagos

## Constitution Check
No gateway, no PAN/CVV, no schema edits en API, decimal exacto, autorización ownership, RFC9457. Header debe igualar paymentId max36, que queda durable en el array existente; no se agrega propiedad.

## Implementación
1. Inspeccionar BookingRepository update condicional y status booking permitido.
2. Cambiar contrato para ignorar o rechazar status/paidAt del cliente y restringir método externo/manual hasta integración real; compatibilidad móvil a revisar.
3. Persistir entrada `pending` y paymentId estable; condicionar saldo/estado atomically; responder replay idempotente.
4. Confirmar que pendiente no ocupa date; no exponer datos personales/pasarela.
5. Testear topología; si transacción no viable, documentar CAS/compensación y recovery antes de aprobar.

Pruebas: Unit; Integration concurrente/replay; Security forged completed/ownership; OpenAPI contract; mutation; smoke. Depende 106 para prácticas idempotentes, no de gateway.
