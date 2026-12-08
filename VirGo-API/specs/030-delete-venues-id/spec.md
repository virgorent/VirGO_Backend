# Spec — 030 DELETE /venues/:id

| Campo | Valor |
|---|---|
| Módulo | `030-delete-venues-id` |
| Endpoint | `DELETE /api/v1/venues/:id` |
| Versión | 1.0.0 |
| Estado | Aprobado por producto (2026-12-07); implementación en curso |
| Fecha | 2026-11-05 |
| Grupo | Gestión de salones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.5 |
| Consumido por Móvil | `025-propietario-herramientas` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Permitir que el propietario cree y mantenga sus salones. Este spec cubre solo `DELETE /api/v1/venues/:id`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Solo el rol `owner` puede dar de baja lógicamente su salón: `status = deleted`, `deletedAt` y `updatedAt` con la fecha actual UTC. |
| RF-02 | Si hay bookings `pending_payment` o `confirmed` con `date` hoy o posterior en hora de México (UTC−6), responde 409 y no modifica nada. |
| RF-03 | La baja lógica elimina el salón de catálogo, búsqueda por cercanía, favoritos y «Mis salones», sin borrar bookings históricos, reviews ni fotos. |
| RF-04 | En la misma transacción elimina los bloqueos `venueDates` futuros de tipo `blocked` y cambia a `expired` las cotizaciones `sent`/`answered` dirigidas al salón. |
| RF-05 | La invalidez de caché abarca catálogo, detalle y salones del dueño. |
| RF-06 | Un salón `deleted` no se puede editar, publicar ni restaurar desde la API. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** un salón propio sin bookings activos, **cuando** se elimina, **entonces** recibe 204, fija `status=deleted` y `deletedAt`, y desaparece del catálogo, búsqueda, favoritos y «Mis salones». |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** una booking `pending_payment` o `confirmed` de hoy/futura (hora de México), **cuando** se intenta eliminar el salón, **entonces** recibe 409 y no cambia salón, fechas, cotizaciones ni favoritos. |
| CA-04 | **Dado** un salón ajeno o inexistente, **cuando** se solicita, **entonces** recibe 404 sin revelar recursos. |
| CA-05 | **Dado** un salón eliminado, **cuando** se consulta catálogo, búsqueda cercana, favoritos o «Mis salones», **entonces** no aparece. |
| CA-06 | **Dado** que el salón tiene historial pasado, **cuando** se da de baja, **entonces** se conservan sus reservas y reseñas; la reserva conserva el nombre del salón y sus fotos permanecen. |
| CA-07 | **Dado** que el salón tiene bloqueos futuros, **cuando** se da de baja, **entonces** se eliminan solo sus `venueDates` `blocked` con fecha posterior a hoy; cotizaciones abiertas pasan a `expired`. |

## 5. Fuera de alcance

- Otros endpoints del grupo Gestión de salones.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Resueltas: baja lógica `status=deleted`; `deletedAt` opcional en el catálogo; reservas/reseñas históricas y fotos se conservan. | Producto (2026-12-07) |
