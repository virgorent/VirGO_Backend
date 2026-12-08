# Plan — 076 PATCH /bookings/:id/status

## Contrato

`PATCH /api/v1/bookings/{id}/status`, autenticación requerida, rol dueño (`venue_owner`), éxito 200; Problem Details 400/403/404/409. Cuerpo: `{ "status": "confirmed" | "cancelled" }`.

## Reglas transaccionales

- Confirmar: comprobar `pending_payment`, propiedad, e insertar fecha reservada de forma exclusiva; actualizar estado solo si la inserción fue exitosa.
- Cancelar pendiente: registrar `cancelled`, `cancellation.at` y `cancellation.refund = 0`.
- Cancelar confirmada: borrar fecha exacta por venue/date/bookingId, abortar si no se eliminó exactamente una; registrar refund igual al anticipo y marcar cancelada.
- `cancellation.refund` es un importe registrado, no una operación de pago.
- No usar el endpoint para cancelación del cliente; la regla 069 sigue siendo la autoridad para ese flujo.

## Pruebas

- Integración de transiciones, autorización, status inválido y booking inexistente.
- Conflicto de fecha y atomicidad del estado.
- Liberación exacta, falta de fecha en una booking confirmada y refund calculado.
- Prueba Mongo con replica set/Testcontainers cuando el entorno esté disponible.
