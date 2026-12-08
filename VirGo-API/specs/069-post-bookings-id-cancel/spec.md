# Spec — 069 POST /bookings/:id/cancel

| Campo | Valor |
|---|---|
| Módulo | `069-post-bookings-id-cancel` |
| Endpoint | `POST /api/v1/bookings/:id/cancel` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Fecha | 2026-11-05 |
| Grupo | Cancelar reservación |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.9 |
| Consumido por Móvil | PR #54 `BookingsApi` no declara cancelación; requiere coordinación móvil |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Cancelar una reservación según la política. Este spec cubre solo `POST /api/v1/bookings/:id/cancel`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Cancelar reservación: cancelar según la política. |
| RF-02 | La API no calcula ni declara reembolso monetario sin una política aprobada; cancelar no implica que se haya reembolsado un monto. |
| RF-03 | Elimina `venueDates` por `venueId`, `date` y `bookingId`; si no coincide, aborta. |
| RF-04 | Es una transacción. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `POST /api/v1/bookings/:id/cancel` con datos válidos, **entonces** recibe 200. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** que la app del PR #54 no declara una operación de cancelación en `BookingsApi`, **cuando** se actualiza este endpoint, **entonces** no se lo presenta como integrado en Móvil ni se cambia su ruta sin una actualización coordinada del cliente. |
| CA-05 | **Dado** que no hay política aprobada, **cuando** la reservación se cancela, **entonces** la respuesta no promete ni emite un reembolso calculado. |

## 5. Fuera de alcance

- Otros endpoints del grupo Cancelar reservación.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | Reprogramar (C33): `VirGo-Database` lo marca pendiente y no tiene endpoint. | Equipo |
| P-02 | La política de cancelación/reembolso no está aprobada. ¿Qué estados, actor, ventana temporal y montos de reembolso aplican? Hasta resolverla, no fijar porcentaje ni automatizar un reembolso. | Equipo |
