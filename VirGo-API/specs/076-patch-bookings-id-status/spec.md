# Spec — 076 PATCH /bookings/:id/status

| Campo | Valor |
|---|---|
| Módulo | `076-patch-bookings-id-status` |
| Endpoint | `PATCH /api/v1/bookings/{id}/status` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Grupo | Estado de reservación |

## 1. Contexto y objetivo

Permitir al dueño del salón confirmar manualmente el anticipo recibido o cancelar una reservación. Las transiciones deben actualizar `bookings` y `venueDates` atómicamente, sin procesar pagos reales.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Acepta `{ "status": "confirmed" | "cancelled" }`; solo el dueño del salón puede invocarlo. |
| RF-02 | `pending_payment → confirmed` inserta `venueDates` (`kind: booked`, `bookingId`); si la fecha está ocupada responde 409 y conserva `pending_payment`. |
| RF-03 | `pending_payment → cancelled` cambia estado y registra cancelación con reembolso cero; no hay fecha que liberar ni dinero que mover. |
| RF-04 | `confirmed → cancelled` elimina `venueDates` por `venueId`, `date` y `bookingId`; si no coincide, aborta la operación. |
| RF-05 | Al cancelar una confirmada por el dueño, registra `cancellation.at` y `cancellation.refund` igual al 100% del anticipo. No se ejecuta movimiento real de dinero. |
| RF-06 | Solo se permiten las transiciones anteriores; estado inválido o transición no permitida responde 400 o 409 sin mutación. |
| RF-07 | Las operaciones que afectan booking y `venueDates` usan una transacción. |
| RF-08 | Éxito devuelve 200 con la reserva actualizada; errores 400, 403, 404 y 409 usan Problem Details. |

## 3. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | Confirmar reserva pendiente disponible responde 200 y crea el bloqueo de fecha. |
| CA-02 | Confirmar fecha ocupada responde 409 y reserva permanece `pending_payment`. |
| CA-03 | Cancelar pendiente responde 200, refund 0 y no altera `venueDates`. |
| CA-04 | Cancelar confirmada libera únicamente su `venueDates` y registra reembolso igual al anticipo. |
| CA-05 | Falta de coincidencia exacta de la fecha bloqueada aborta y no cambia la reserva. |
| CA-06 | Recurso inexistente responde 404; dueño incorrecto 403; transición no permitida 409; cuerpo inválido 400. |
| CA-07 | Dos confirmaciones concurrentes para la misma fecha no pueden reservarla ambas. |

## 4. Fuera de alcance

- Procesamiento o devolución real de dinero; pagos simulados conforme a 070.
- Cancelación iniciada por el cliente; permanece bajo la política de 069 (50% con 30 días o más, de otro modo 0).
- Cambios al esquema administrado por VirGo-Database.
