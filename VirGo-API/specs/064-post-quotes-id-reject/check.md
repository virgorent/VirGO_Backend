# Check — 064 POST /quotes/:id/reject

| Campo | Valor |
|---|---|
| Módulo | `064-post-quotes-id-reject` |
| Estado del spec | Borrador |
| Revisó | — |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `QuoteDecisionTests.ClientDecidesAnAnsweredQuote(reject)` | ✅ |
| CA-02 | `QuoteDecisionTests.DecisionsRequireAToken(reject)` | ✅ |
| CA-03 | `AnotherClientGetsNotFoundAndTheQuoteDoesNotChange`, `TheVenueOwnerCannotDecideForTheClient` (403), `UnknownOrInvalidQuoteIsNotFound` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | `QuoteDecisionTests`: decisión, 409 sin respuesta y decisión final (`AQuoteWithoutAnAnswerCannotBeDecided`, `ADecisionIsFinal`), estado `rejected` persistido | ✅ |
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
