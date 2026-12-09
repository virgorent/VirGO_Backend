# Spec — 042 DELETE /providers/me/gigs/:id

| Campo | Valor |
|---|---|
| Módulo | `042-delete-providers-me-gigs-id` |
| Endpoint | `DELETE /api/v1/providers/me/gigs/:id` |
| Versión | 1.0.0 |
| Estado | Aprobado por ccabrera-dev8 en chat (2026-12-09) |
| Fecha | 2026-11-05 |
| Grupo | Agenda del proveedor |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.6 |
| Consumido por Móvil | `027-proveedor-inicio-agenda` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Permitir que el proveedor organice sus servicios por semana. Este spec cubre solo `DELETE /api/v1/providers/me/gigs/:id`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Agenda del proveedor: eliminar un servicio capturado a mano. Responde 204 y lo borra de forma definitiva. |
| RF-02 | Solo sobre la agenda propia; un servicio ajeno, inexistente o con id inválido responde 404. |
| RF-03 | Un servicio que viene de una cotización aceptada (`quoteId`) no se borra: responde 409 «Este servicio viene de una cotización aceptada.». Se cancela desde la reserva o la cotización. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `DELETE /api/v1/providers/me/gigs/:id` con datos válidos, **entonces** recibe 204. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** un servicio con `quoteId`, **cuando** se pide borrarlo, **entonces** recibe 409 y el servicio sigue en la agenda. |

## 5. Fuera de alcance

- Otros endpoints del grupo Agenda del proveedor.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | ¿Se puede eliminar un servicio ligado a una reservación? **Decidido:** no; responde 409 (RF-03). | ccabrera-dev8 |
