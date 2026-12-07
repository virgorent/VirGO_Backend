# Spec — 074 POST /reviews

| Campo | Valor |
|---|---|
| Módulo | `074-post-reviews` |
| Endpoint | `POST /api/v1/reviews` |
| Versión | 1.0.0 |
| Estado | Aprobado por usuario (2026-12-07) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `019-compartir-calificar` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Permitir que una persona cliente deje una reseña de un salón después de una reservación propia. Este spec cubre solo `POST /api/v1/reviews`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Solo el rol `client` puede crear una reseña de destino `venue`, con `targetId` y `bookingId` UUID. |
| RF-02 | La reservación debe pertenecer al cliente, corresponder al salón indicado, tener estado `confirmed` y fecha anterior a la fecha UTC actual; el `authorId` proviene del token. |
| RF-03 | Se acepta `stars` de 1 a 5 y `text` de 1 a 1000 caracteres; una reseña duplicada por autor y salón devuelve 409. |
| RF-04 | Respuesta 201 usa el DTO `Review` de Móvil: `id`, `authorName`, `stars`, `text`, `createdAt`, `reply`. |
| RF-05 | Crear la reseña actualiza el agregado `venues.rating` de forma consistente. |
| RF-06 | Si el borrado definitivo (018) elimina una reseña de salón, el agregado del salón refleja las reseñas restantes. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `POST /api/v1/reviews` con datos válidos, **entonces** recibe 201. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un dato inválido o un texto de 1500 caracteres, **cuando** se envía, **entonces** recibe 400 en Problem Details, nunca 500. |
| CA-04 | **Dado** un `bookingId` inexistente recibe 404; si pertenece a otra persona recibe 403; si corresponde a otro salón recibe 400 en `bookingId`; si está cancelado, no confirmado o su fecha es hoy/futura en UTC recibe 409; ningún caso muta datos. |
| CA-05 | **Dado** el mismo cliente que ya reseñó ese salón, **cuando** vuelve a enviar la reseña, **entonces** recibe 409 Problem Details y no crea otra reseña. |
| CA-06 | **Dado** una reseña válida, **cuando** se guarda, **entonces** `venues.rating.average/count` se actualizan consistentemente y la respuesta sigue el DTO móvil. |
| CA-07 | **Dado** dos solicitudes concurrentes del mismo cliente/salón, **cuando** ambas intentan crear reseña, **entonces** solo una se persiste y el rating aumenta una vez. |
| CA-08 | **Dado** una reseña creada, **cuando** se devuelve, **entonces** usa `ReviewDto` de Móvil y no expone `authorId`. |
| CA-09 | **Dado** que el borrado de cuenta elimina una reseña de salón, **cuando** termina, **entonces** se recalculan `venues.rating.average/count` de los salones restantes. |

## 5. Fuera de alcance

- Otros endpoints del grupo Reseñas.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | Resuelta: booking `confirmed` y `date` estrictamente anterior a la fecha UTC actual; `pending_payment`, `cancelled`, hoy y fechas futuras no son elegibles. | Aprobación del usuario (2026-12-07) |
