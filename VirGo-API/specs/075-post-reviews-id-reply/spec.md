# Spec — 075 POST /reviews/:id/reply

| Campo | Valor |
|---|---|
| Módulo | `075-post-reviews-id-reply` |
| Endpoint | `POST /api/v1/reviews/:id/reply` |
| Versión | 1.0.0 |
| Estado | Borrador; contrato móvil cotejado, pendiente aprobación |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `025-propietario-herramientas`, `029-proveedor-resenas-estadisticas` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Permitir que la persona propietaria del salón, o el proveedor dueño del perfil objetivo, cree o edite una respuesta pública a una reseña. Este spec cubre solo `POST /api/v1/reviews/:id/reply`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | El rol `owner` responde reseñas de salones propios; el rol `provider` responde reseñas asociadas a su propio perfil. El target type debe coincidir con el rol y recurso. |
| RF-02 | El cuerpo es `{ "text": "…" }`, con texto de hasta 1000 caracteres; crea o reemplaza `reply.text` y `reply.at` UTC. |
| RF-03 | La respuesta HTTP 200 contiene el `Review` DTO de Móvil, incluyendo `reply: { text, at }`. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `POST /api/v1/reviews/:id/reply` con datos válidos, **entonces** recibe 200. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** un dato inválido o un texto de 1500 caracteres, **cuando** se envía, **entonces** recibe 400 en Problem Details, nunca 500. |
| CA-05 | **Dado** owner/provider ajeno al destino, **cuando** intenta responder, **entonces** recibe 403/404 sin modificar la reseña. |
| CA-06 | **Dado** una reseña propia del destino, **cuando** se envía una respuesta nueva o editada, **entonces** recibe 200 con `reply.text` y `reply.at` actualizados. |

## 5. Fuera de alcance

- Otros endpoints del grupo Reseñas.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Sin preguntas abiertas; Cesar confirmó respuesta por owner para venue y provider para su perfil. | — |
