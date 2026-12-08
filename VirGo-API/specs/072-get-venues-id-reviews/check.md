# Check — 072 GET /venues/:id/reviews

| Campo | Valor |
|---|---|
| Módulo | `072-get-venues-id-reviews` |
| Estado del spec | Aprobado por usuario (2026-12-07) |
| Revisó | Aprobación del responsable, chat 2026-12-07 |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Criterio | Evidencia | Estado |
|---|---|---|---|
| CA-01 | GET público sin token | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-02 | Summary y ReviewDto | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-03 | ID inválido/no publicado -> 404 | `ReviewsTests.PublicReviewsReturnNotFoundForInvalidOrUnpublishedVenues` | ✅ |
| CA-04 | Reply con texto y fecha UTC | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-05 | DTO público no expone `authorId` | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply` | ✅ |
| CA-06 | Default móvil y metadata de página | `ReviewsTests.ClientCanCreateReviewAndVenueOwnerCanReply`; límites en `PagingTests` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | ➖ Mapping trivial cubierto por integración | ➖ |
| Integración | `ReviewsTests` | ✅ |
| Seguridad | Ruta pública solo venue publicado; no expone `authorId` (`ReviewsTests`) | ✅ |
| Contrato/OpenAPI | `MobileContractTests.OpenApiPublishesEveryEndpoint` (GET reviews) | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | ➖ Sin cuerpo | ➖ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.
