# Spec — 081 GET /favorites

| Campo | Valor |
|---|---|
| Módulo | `081-get-favorites` |
| Endpoint | `GET /api/v1/favorites` |
| Versión | 1.0.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-11-05 |
| Grupo | Favoritos |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.12 |
| Consumido por Móvil | `021-favoritos-perfil` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Guardar salones y proveedores. Este spec cubre solo `GET /api/v1/favorites`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Una persona autenticada con rol `client` puede consultar sus propios favoritos; nunca recibe favoritos de otra persona. |
| RF-02 | Cada elemento expone `targetType` (`venue` o `provider`), `targetId`, `name`, `photoUrl` y `rating`, conforme a `FavoritesResponseDto`. |
| RF-03 | Acepta `page` (1–500, predeterminado 1) y `pageSize` (1–100, predeterminado 100); devuelve `data` y `page: { number, size, hasMore }` según el spec 103. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** un `client` autenticado, **cuando** llama a `GET /api/v1/favorites`, **entonces** recibe 200 con `data` compatible con `FavoritesResponseDto` y metadatos de paginación del spec 103. |
| CA-02 | **Dado** una solicitud sin token, con token inválido o rol distinto de `client`, **cuando** llega, **entonces** recibe 401 o 403 en Problem Details. |
| CA-03 | **Dado** favoritos de varias personas, **cuando** una persona lista los suyos, **entonces** solo recibe elementos cuyo `userId` corresponde a su claim `sub`. |
| CA-04 | **Dado** parámetros de página fuera de rango, **cuando** se solicita el listado, **entonces** recibe 400 con error en `page` o `pageSize`. |

## 5. Fuera de alcance

- Otros endpoints del grupo Favoritos.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Sin preguntas abiertas | — |
