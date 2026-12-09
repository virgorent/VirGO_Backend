# Spec — 076 PATCH /reviews/:id

| Campo | Valor |
|---|---|
| Módulo | `076-patch-reviews-id` |
| Endpoint | `PATCH /api/v1/reviews/:id` |
| Versión | 1.0.0 |
| Estado | Aprobado por ccabrera-dev8 en chat (2026-12-09) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `019-compartir-calificar` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Publicar y responder reseñas. Este spec cubre solo `PATCH /api/v1/reviews/:id`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Solo quien escribió la reseña (rol client) puede cambiar `stars` (1–5) y `text` (1–1000, con moderación). Ambos son opcionales, pero al menos uno es obligatorio. |
| RF-02 | El rating del salón se recalcula. La respuesta del dueño se conserva. |
| RF-03 | Las listas públicas de reseñas añaden `mine: true` en las reseñas de la persona que consulta con sesión; sin sesión siempre es `false`. No se expone el id del autor. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `PATCH /api/v1/reviews/:id` con datos válidos, **entonces** recibe 200. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** un dato inválido o un texto de 1500 caracteres, **cuando** se envía, **entonces** recibe 400 en Problem Details, nunca 500. |
| CA-05 | **Dado** una reseña de 5 estrellas que se cambia a 3, **cuando** se consulta el salón, **entonces** su rating refleja el cambio. |

## 5. Fuera de alcance

- Otros endpoints del grupo Reseñas.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | Editar y eliminar reseñas siguen sin decisión. **Decidido:** solo la persona autora; reseña ajena o inexistente responde 404. | ccabrera-dev8 |
