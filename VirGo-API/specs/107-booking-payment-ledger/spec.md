# 107 — Registro consistente de pagos de reservación (ledger manual/sandbox)

| Campo | Valor |
|---|---|
| Estado | Borrador; solo ejecución sandbox/manual |
| Operación | Modifica `POST /api/v1/bookings/{id}/payments` existente |
| Dependencias | 000, 009, 010, 031, 106 |

## Propósito y límite
Guardar un pago reportado de forma consistente y deduplicada; no autorizar un cargo ni afirmar liquidación bancaria. En tanto no se decida pasarela, esta operación solo admite pago `external` manual/sandbox y marca el origen como no verificado fuera de la response pública. No se agregan endpoints.

## HTTP contrato
POST `/api/v1/bookings/{id}/payments`; `id` UUID; JWT role client; `Idempotency-Key` obligatorio, 1–100 chars; JSON application/json; sin query. Request DTO actual `CreatePaymentRequest`: `paymentId` string 1–36; `concept` 1–150; `amount` decimal >0; `method` `external` (hasta aprobación gateway); `reference?` <=100; `status` no lo decide el cliente: servidor fija `pending` para registro no conciliado; `paidAt?` ignorado/no aceptado en modalidad sandbox.

```json
{"paymentId":"manual-ref-123","concept":"Anticipo","amount":18000.00,"method":"external","reference":"transferencia reportada"}
```

Response `201 BookingResponse` primera alta; `200` replay equivalente. PaymentResponse: `paymentId,concept,amount,method,status,paidAt?`; status `pending` hasta verificación autorizada; BookingResponse no expone ids internos. Errores RFC9457 400 inválido/saldo; 401/403; 404 booking no visible; 409 clave/id inconsistente, estado booking no pagable, concurrencia; 503 si dependencia no disponible.

## Reglas
`Idempotency-Key` debe ser idéntico a `paymentId` (1..36 chars) para reutilizar la clave estable existente sin cambiar schema; valores distintos se rechazan 400. La deduplicación durable se hace por paymentId dentro del booking, compara payload y retorna original solo si coincide; payload distinto devuelve 409. El header actual max 100 se endurece a max 36 para esta ruta y se alinea con el schema. No guardar nueva propiedad ni hacer DDL desde API.

Sumar pagos completed solo desde transición autorizada, nunca desde petición cliente. Payment `pending` no confirma booking ni bloquea venueDates. Solo flujo confiable de conciliación puede pasar a completed; gateway/webhook queda fuera de alcance. No modificar refund. Validar `amount <= balance` dentro de operación condicional para no sobrepagar. Cambio de payment + booking state + reservation debe ser transacción si topology soporta; en caso contrario operación condicional con recuperación segura. Colecciones bookings/venueDates; interfaces BookingRepository/AvailabilityRepository.

## Criterios de aceptación y pruebas
1. Client solo puede añadir a booking propio pagable; owner/provider no puede registrar por el cliente.
2. Repetir paymentId con mismo payload devuelve mismo resultado; payload distinto 409; dos peticiones concurrentes no sobrepagan.
3. Entrada no puede marcar `completed`, alterar `paidAt` o cambiar `refunded`.
4. Pending no confirma ni reserva fecha; sólo reconciliación interna probada permite transición.
5. No se almacena PAN/CVV ni se revela gatewayToken.
6. Amount límite/saldo y límite+0.01; precision y rounding son decimal exacto.
7. Tests unitarios de balance/estados; Integration de replay/race/schema; security ownership/forged status; contract OpenAPI/error; mutation/smoke. Sin gateway real ni webhook.

## Decisiones de bloqueo
Pago gateway/proveedor, aceptación de pago manual en efectivo/transferencia como pago real, reembolso y conciliación no pueden inferirse. Spec es ejecutable solo para registro sandbox claramente `pending`; confirmación cobrada requiere spec aparte. El encadenamiento header=paymentId evita schema change.
