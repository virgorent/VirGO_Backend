# Check — 063 POST /quotes/:id/accept

| Campo | Valor |
|---|---|
| Módulo | `063-post-quotes-id-accept` |
| Estado del spec | Borrador |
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

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | `QuoteDecisionTests`: decisión, 409 sin respuesta y decisión final (`AQuoteWithoutAnAnswerCannotBeDecided`, `ADecisionIsFinal`), estado `accepted` persistido | ✅ |
| Seguridad | 401 sin token, 403 al propietario, 404 a otro cliente y con id inyectado (`' OR 1=1 --`) | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | ➖ Sin cuerpo | ➖ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.

## 6. Hallazgos de la prueba (2026-11-29)

| Requerimiento | Estado | Nota |
|---|---|---|
| RF-04 `Idempotency-Key` al aceptar | ❌ No implementado | `/accept` no lee la cabecera; un doble toque responde 409 en el segundo intento, sin repetir el 200 |
| RF-05 Vigencia de 15 días | ❌ No implementado en `/accept` | Una respuesta de más de 15 días se puede aceptar; solo el worker vence cotizaciones |
| Contrato con Móvil | ✅ Probado | Reservar con `quoteId` ya acepta; si antes se llamó a `/accept`, `POST /bookings` responde 400 (`AnAcceptedQuoteCannotBeBookedAgain`) |
