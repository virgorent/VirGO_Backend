# Spec — 083 DELETE /favorites/:targetType/:targetId

| Campo | Valor |
|---|---|
| Módulo | `083-delete-favorites-targettype-targetid` |
| Endpoint | `DELETE /api/v1/favorites/:targetType/:targetId` |
| Versión | 1.0.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-11-05 |
| Grupo | Favoritos |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.12 |
| Consumido por Móvil | `005-explorar-salones`, `006-detalle-salon` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Guardar salones y proveedores. Este spec cubre solo `DELETE /api/v1/favorites/:targetType/:targetId`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Una persona autenticada con rol `client` puede borrar solo su propio favorito por `targetType` y `targetId`. |
| RF-02 | `targetType` solo acepta `venue` o `provider`; un favorito de otra persona se trata como inexistente. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** un `client` autenticado y su favorito, **cuando** llama a `DELETE /api/v1/favorites/{targetType}/{targetId}`, **entonces** recibe 204 sin cuerpo. |
| CA-02 | **Dado** una solicitud sin token, con token inválido o rol distinto de `client`, **cuando** llega, **entonces** recibe 401 o 403 en Problem Details. |
| CA-03 | **Dado** un destino con tipo inválido, inexistente o favorito de otra persona, **cuando** se solicita, **entonces** recibe 404 sin revelar información ajena. |

## 5. Fuera de alcance

- Otros endpoints del grupo Favoritos.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Sin preguntas abiertas; la ruta por destino `{targetType}/{targetId}` coincide con `FavoritesApi` móvil. | — |
