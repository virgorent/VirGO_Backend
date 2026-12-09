# Spec — 047 DELETE /events/:id

| Campo | Valor |
|---|---|
| Módulo | `047-delete-events-id` |
| Endpoint | `DELETE /api/v1/events/:id` |
| Versión | 1.0.0 |
| Estado | Aprobado por ccabrera-dev8 en chat (2026-12-09) |
| Fecha | 2026-11-05 |
| Grupo | Eventos |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.7 |
| Consumido por Móvil | `014-mi-evento` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Permitir crear y planear un evento en un solo lugar. Este spec cubre solo `DELETE /api/v1/events/:id`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Eventos: baja lógica. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `DELETE /api/v1/events/:id` con datos válidos, **entonces** recibe 204. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** un evento con invitados y pendientes, **cuando** se borra, **entonces** `GET /events/:id`, `/guests` y `/tasks` responden 404 y el evento ya no sale en `GET /events`. |

## 5. Fuera de alcance

- Otros endpoints del grupo Eventos.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | No hay campo para baja lógica. **Decidido:** baja definitiva del evento con sus invitados y pendientes. Las cotizaciones y reservas conservan su `eventId` como historial. | ccabrera-dev8 |
