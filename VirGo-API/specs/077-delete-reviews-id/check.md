# Check — 077 DELETE /reviews/:id

| Campo | Valor |
|---|---|
| Módulo | `077-delete-reviews-id` |
| Estado del spec | Aprobado por ccabrera-dev8 en chat (2026-12-09) |
| Revisó | Pendiente de revisión en el PR |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [x] Preguntas abiertas respondidas (decisión de ccabrera-dev8, 2026-12-09).

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `ReviewsTests.AuthorCanEditAndDeleteOwnReviewAndRatingIsRecalculated` | ✅ |
| CA-02 | `ReviewsTests.AuthorCanEditAndDeleteOwnReviewAndRatingIsRecalculated` | ✅ |
| CA-03 | `ReviewsTests.AuthorCanEditAndDeleteOwnReviewAndRatingIsRecalculated` | ✅ |
| CA-04 | `ReviewsTests.AuthorCanEditAndDeleteOwnReviewAndRatingIsRecalculated` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: 201, 0 fallas | ✅ |
| Integración | Totales: 341 (338 pasan, 3 omitidas), 0 fallas | ✅ |
| Seguridad | Totales: — | ⏳ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | ➖ Sin cuerpo | ➖ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.
