# Check — 075 POST /reviews/:id/reply

| Campo | Valor |
|---|---|
| Módulo | `075-post-reviews-id-reply` |
| Estado del spec | Aprobado por usuario (2026-12-07) |
| Revisó | Aprobación del responsable, chat 2026-12-07 |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Criterio | Evidencia | Estado |
|---|---|---|---|
| CA-01 | Owner responde reseña de salón | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-02 | Sin sesión recibe 401; client recibe 403 | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-03 | Recurso ajeno no se modifica/revela | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-04 | Texto inválido -> Problem Details field error | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-05 | Provider solo responde target propio/destino matching | `ReviewHandlerTests.ProviderCanReplyOnlyToAReviewForTheirOwnProviderProfile` | ✅ |
| CA-06 | Crear/reemplazar reply produce ReviewDto | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | `ReviewHandlerTests` | ✅ |
| Integración | `ReviewsTests` | ✅ |
| Seguridad | Ownership/role cases en `ReviewsTests` | ✅ |
| Contrato/OpenAPI | `MobileContractTests.OpenApiPublishesEveryEndpoint` (POST reply) | ✅ |
| Mongo persistence/schema | Reply upsert con validator estricto | ⛔ Sin fixture Mongo/Testcontainers local |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | 1000 aceptado; 1001/1500 -> 400 por campo (`ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply`) | ✅ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.
