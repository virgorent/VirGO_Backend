# Spec — 072 GET /venues/:id/reviews

| Campo | Valor |
|---|---|
| Módulo | `072-get-venues-id-reviews` |
| Endpoint | `GET /api/v1/venues/:id/reviews` |
| Versión | 1.0.0 |
| Estado | Borrador; contrato alineado a `VirGO_Movil` PR #54, pendiente aprobación |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `006-detalle-salon`, `025-propietario-herramientas` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Permitir consultar públicamente las reseñas de un salón desde su detalle. Este spec cubre solo `GET /api/v1/venues/:id/reviews`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Cualquier persona puede consultar las reseñas de un salón publicado. |
| RF-02 | La respuesta contiene `rating`, `count` y `data`; cada reseña contiene `id`, `authorName`, `stars`, `text`, `createdAt` y `reply` cuando existe. |
| RF-03 | `rating` y `count` corresponden al agregado guardado en el salón; las reseñas se ordenan de más nuevas a más antiguas. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** cualquier persona, **cuando** llama a `GET /api/v1/venues/:id/reviews` con datos válidos, **entonces** recibe 200. |
| CA-02 | **Dado** un salón publicado con reseñas, **cuando** se consulta, **entonces** recibe `{ rating, count, data }` y cada `Review` usa el DTO documentado por Móvil. |
| CA-03 | **Dado** un salón inexistente, no publicado o con ID inválido, **cuando** se consulta, **entonces** recibe 404 Problem Details sin revelar recursos no públicos. |
| CA-04 | **Dado** una reseña con respuesta, **cuando** aparece en `data`, **entonces** `reply` contiene `{ text, at }`; si no hay respuesta, es `null`/ausente según serialización acordada. |

## 5. Fuera de alcance

- Otros endpoints del grupo Reseñas.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Sin preguntas abiertas | — |
