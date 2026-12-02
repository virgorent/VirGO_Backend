# Check — 063 POST /quotes/:id/accept

| Campo | Valor |
|---|---|
| Módulo | `063-post-quotes-id-accept` |
| Estado del spec | Borrador; implementación lista para revisión |
| Revisó | — |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `QuoteDecisionTests.ClientDecidesAnAnsweredQuote(accept)` | ✅ |
| CA-02 | `QuoteDecisionTests.DecisionsRequireAToken(accept)` | ✅ |
| CA-03 | `AnotherClientGetsNotFoundAndTheQuoteDoesNotChange`, `TheVenueOwnerCannotDecideForTheClient` (403), `UnknownOrInvalidQuoteIsNotFound` | ✅ |
| CA-04 | `AcceptanceIsIdempotentForTheSameKeyAndRejectsDifferentKeys` | ✅ |
| CA-05 | `AcceptanceExpiresAfterFifteenDays` | ✅ |
| CA-06 | `AcceptanceRequiresAnIdempotencyKey` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | `JobTests.QuotesExpireOpenQuotesWithPastEventsOrOlderThanFifteenDays` | ✅ |
| Integración | `QuoteDecisionTests`: decisión, replay idempotente, clave diferente, falta de clave y vencimiento | ✅ |
| Seguridad | 401 sin token, 403 al propietario, 404 a otro cliente y con id inyectado (`' OR 1=1 --`) | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | ➖ Sin cuerpo | ➖ |

## 4. PR y despliegue

- [ ] PR: pendiente de crear
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.

## 6. Hallazgos de la prueba (2026-11-29)

| Requerimiento | Estado | Nota |
|---|---|---|
| RF-04 `Idempotency-Key` al aceptar | ✅ Implementado | `/accept` requiere clave; repetición de misma clave retorna 200 y una distinta retorna 409 |
| RF-05 Vigencia de 15 días | ✅ Implementado | `/accept` respeta `response.validUntil` (15 días desde la respuesta); `quotes.expire` las vence en el worker |
| Contrato con Móvil | ✅ Probado | Reservar con `quoteId` ya acepta; si antes se llamó a `/accept`, `POST /bookings` responde 400 (`AnAcceptedQuoteCannotBeBookedAgain`) |
