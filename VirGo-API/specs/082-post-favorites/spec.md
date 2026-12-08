# Spec — 082 POST /favorites

| Campo | Valor |
|---|---|
| Módulo | `082-post-favorites` |
| Endpoint | `POST /api/v1/favorites` |
| Versión | 1.0.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-11-05 |
| Grupo | Favoritos |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.12 |
| Consumido por Móvil | `005-explorar-salones`, `006-detalle-salon` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Guardar salones y proveedores. Este spec cubre solo `POST /api/v1/favorites`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Una persona autenticada con rol `client` puede agregar a sus favoritos un salón o proveedor publicado. |
| RF-02 | `targetType` solo acepta `venue` o `provider`; `targetId` identifica el destino publicado. |
| RF-03 | `name`, `photoUrl` y `rating` se obtienen del destino en el servidor; los valores opcionales enviados por el cliente no son fuente de verdad. |
| RF-04 | El índice único `{ userId, targetType, targetId }` impide duplicados; repetir el alta responde 409 Conflict, no es idempotente. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** un `client` autenticado y un destino publicado con `targetType=venue` o `provider`, **cuando** llama a `POST /api/v1/favorites`, **entonces** recibe 201 y un favorito con datos copiados del destino. |
| CA-02 | **Dado** una solicitud sin token, con token inválido o rol distinto de `client`, **cuando** llega, **entonces** recibe 401 o 403 en Problem Details. |
| CA-03 | **Dado** un destino inválido, inexistente, no publicado, `targetType` distinto de `venue`/`provider` o un payload inválido, **cuando** se envía, **entonces** recibe 400 o 404 según corresponda, nunca 500. |
| CA-04 | **Dado** que el mismo usuario ya guardó el mismo destino, **cuando** repite el alta, **entonces** recibe 409 Conflict por el índice único. |

## 5. Fuera de alcance

- Otros endpoints del grupo Favoritos.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Sin preguntas abiertas | — |
