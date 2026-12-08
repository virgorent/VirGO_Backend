# Check — 074 POST /reviews

| Campo | Valor |
|---|---|
| Módulo | `074-post-reviews` |
| Estado del spec | Aprobado por usuario (2026-12-07) |
| Revisó | Aprobación del responsable, chat 2026-12-07 |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Criterio | Evidencia | Estado |
|---|---|---|---|
| CA-01 | Cliente con booking elegible crea review 201 | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-02 | Sin JWT o rol distinto recibe 401/403 | `ReviewsTests.ReviewCreationRequiresClientAuthentication` | ✅ |
| CA-03 | Input inválido -> 400 por campo, no 500 | `ReviewsTests.ReviewValidationReturnsPerFieldProblemDetails` | ✅ |
| CA-04 | Booking inexistente/ajeno/mismatch/no elegible, sin mutación | `ReviewsTests.ReviewRequiresAnOwnedConfirmedPastBookingForTheSameVenue` | ✅ |
| CA-05 | Duplicate por autor/venue -> 409 | `ReviewsTests.DuplicateReviewReturns409WithoutIncrementingRatingTwice` | ✅ |
| CA-06 | Rating aggregate actualizado | `ReviewsTests.RatingAverageAndCountTrackDistinctReviewers` | ✅ |
| CA-07 | Concurrencia: una reseña/rating incrementado | `ReviewsTests.DuplicateReviewReturns409WithoutIncrementingRatingTwice` | ✅ |
| CA-08 | ReviewDto compatible/no expone authorId | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-09 | Borrado de cuenta elimina review y recalcula rating | `ReviewsTests.AccountDeletionRemovesReviewAndRecalculatesVenueRating` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | `ReviewHandlerTests.CreateReviewRequiresAnOwnedConfirmedBookingBeforeUtcEventDate` | ✅ |
| Integración | 9 `ReviewsTests`, incluyendo purge/re-rating al borrar cuenta | ✅ |
| Seguridad | Ownership, booking y rol en `ReviewsTests` | ✅ |
| Contrato/OpenAPI | `MobileContractTests.OpenApiPublishesEveryEndpoint` (POST reviews) | ✅ |
| Mongo account purge transaction + re-rating | `MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating` contra MongoDB 8.0 replica set | ✅ |
| Mongo review repository/schema integration | `MongoReviewRepository` contra replica set con validator estricto | ⏳ Fixture con validator estricto pendiente |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | 1000 aceptado, 1001/1500 -> 400 por campo | `ReviewsTests.ReviewTextAccepts1000CharactersAndRejects1001`; `ReviewValidationReturnsPerFieldProblemDetails` | ✅ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.
