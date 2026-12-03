# Spec — 091 PATCH /notices/:id/read

| Campo | Valor |
|---|---|
| Módulo | `091-patch-notices-id-read` |
| Endpoint | `PATCH /api/v1/notices/:id/read` |
| Versión | 1.0.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-11-05 |
| Grupo | Notificaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.14 |
| Consumido por Móvil | `020-comunicacion` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Avisar a cada persona lo que requiere su atención. Este spec cubre solo `PATCH /api/v1/notices/:id/read`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Una persona autenticada con rol `client`, `owner` o `provider` puede marcar como leído solo un aviso propio; el servidor fija y persiste `readAt` en UTC. |
| RF-02 | La operación es idempotente: marcar de nuevo conserva el primer `readAt`. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada y un aviso propio, **cuando** llama a `PATCH /api/v1/notices/{id}/read`, **entonces** recibe 200 con el aviso serializado para `NoticeDto` y `readAt` no nulo. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un id inválido, inexistente o perteneciente a otra persona, **cuando** se solicita, **entonces** recibe 404 sin revelar información ajena. |
| CA-04 | **Dado** un aviso ya leído, **cuando** se marca otra vez, **entonces** recibe 200 y conserva el primer `readAt`. |

## 5. Fuera de alcance

- Otros endpoints del grupo Notificaciones.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Sin preguntas abiertas | — |
