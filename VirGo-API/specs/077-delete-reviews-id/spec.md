# Spec — 077 DELETE /reviews/:id

| Campo | Valor |
|---|---|
| Módulo | `077-delete-reviews-id` |
| Endpoint | `DELETE /api/v1/reviews/:id` |
| Versión | 1.0.0 |
| Estado | Aprobado por ccabrera-dev8 en chat (2026-12-09) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `019-compartir-calificar` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Publicar y responder reseñas. Este spec cubre solo `DELETE /api/v1/reviews/:id`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Solo quien escribió la reseña puede borrarla (baja definitiva, junto con la respuesta del dueño). |
| RF-02 | El rating y el conteo del salón se recalculan. Después puede volver a reseñar esa reservación. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `DELETE /api/v1/reviews/:id` con datos válidos, **entonces** recibe 204. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** un salón con una sola reseña, **cuando** se borra, **entonces** su rating queda en 0 con conteo 0. |

## 5. Fuera de alcance

- Otros endpoints del grupo Reseñas.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | Editar y eliminar reseñas siguen sin decisión. **Decidido:** solo la persona autora; reseña ajena o inexistente responde 404. | ccabrera-dev8 |
