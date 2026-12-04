# 110 — Elegibilidad y consistencia de reseña

| Campo | Valor |
|---|---|
| Estado | Borrador; listo para implementación tras confirmar booking lifecycle |
| Operación | Modifica `POST /api/v1/reviews` existente |
| Dependencias | 000, 010, 067, 072–074, 106 |

## Request/response
`POST /api/v1/reviews`; JWT; JSON `application/json`; sin query/path. Request existente `CreateReviewRequest`: `targetType` enum `venue|provider`, `targetId:uuid`, `bookingId?:uuid`, `stars:int 1..5`, `text:string` bounded per DTO/schema. Para venue `bookingId` requerido; para provider la elegibilidad de booking relacionado a proveedor no está representada por bookings schema. Response 201 `ReviewResponse`: id,targetType,targetId,authorName,stars,text,reply?,createdAt (sin authorId si no requiere móvil). Error 400 invalid; 401; 403/404 recurso/booking no visible; 409 duplicate per unique target/author o booking ya reseñado.

```json
{"targetType":"venue","targetId":"aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa","bookingId":"bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb","stars":5,"text":"Servicio excelente"}
```
Response ejemplo: `{"id":"...","targetType":"venue","targetId":"...","authorName":"Ana","stars":5,"text":"Servicio excelente","reply":null,"createdAt":"2027-06-01T18:00:00Z"}`.

## Reglas / almacenamiento
JWT authorId desde `sub`, nunca desde request. Venue review solo booking del usuario, venue igual, estado elegible definido inicialmente `confirmed` según evidencia? **No se puede inferir completed state**: schema booking statuses pending_payment/confirmed/cancelled, no completed. Seleccionar `confirmed` como elegible requiere decisión product; conservador: booking confirmado y evento date pasada para evitar review futura (regla objetivo que necesita aprobar). No permitir venue targets no publicados? historical reviews remain visible; validate exists. Unique DB index `targetType+targetId+authorId` evita una por author/destination, pero no evita mismo booking reseñado múltiples destinos; sólo venue booking matches target. Provider review rule needs relation booking-provider absent; no afirmar verified purchase. Update aggregated venue/provider rating atomically or derive from review reads; cached rating in venues/providers means consistency approach must be defined, no DB schema edit. No aceptar reply en create.

## Criterios de aceptación/pruebas
1. Author identity del token, never client fields.
2. Mismatch booking/author/venue denied; pending/cancelled booking denied.
3. Duplicate destination/author race yields one document and stable 409/ProblemDetails.
4. stars 1..5, length boundaries + schema valid; no arbitrary target type.
5. Provider review cannot be advertised verified until eligible provider booking relationship exists.
6. Unit eligibility; integration uniqueness/race and DB schema; security cross-user; contract; mutation; smoke.

Decisión antes de ejecución: elegibilidad temporal (confirmada vs evento terminado) y rating aggregate strategy. Se puede ejecutar protección ownership/duplicate/schema como parte independiente; no habilitar “verified booking” para provider sin relación modelada.
