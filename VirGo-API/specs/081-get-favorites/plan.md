# Plan — 081 GET /favorites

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
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `GET` | `/api/v1/favorites` | Bearer JWT, rol `client` | 200 | 400, 401, 403, 429, 500 |

La respuesta es `{ "data": [{ "targetType": "venue|provider", "targetId": "<uuid>", "name": "...", "photoUrl": "...", "rating": 4.5 }], "page": { "number": 1, "size": 100, "hasMore": false } }`. `data` coincide con `FavoritesResponseDto`; la app ignora el campo adicional `page`. Los errores siguen el Art. IV.3 (Problem Details).

## 2. Reglas

- Solo el rol `client` puede listar favoritos; el filtro siempre usa el `sub` del token.
- Solo existen `targetType=venue` y `targetType=provider`.
- Aplicar spec 103: `page` 1–500 (predeterminado 1), `pageSize` 1–100 (predeterminado 100), orden `createdAt` descendente y `_id` ascendente como desempate; leer `pageSize + 1` para `hasMore`.

## 3. Datos

Campos vigentes en `VirGo-Database/src/catalog`. La columna «Máx. propuesto» depende de `VirGo-Database` `001` P-05.

### `favorites`

| Campo | Tipo | Req. | Máx. propuesto |
|---|---|---|---|
| `_id` | string | ✅ | — |
| `userId` | string | ✅ | — |
| `targetType` | string, enum: venue, provider | ✅ | — |
| `targetId` | string | ✅ | — |
| `name` | string | ✅ | 100 |
| `photoUrl` | string | ✅ | 500 |
| `rating` | number | ✅ | — |
| `createdAt` | date | ✅ | — |

## 4. Estrategia de pruebas

| Tipo | Casos |
|---|---|
| Unitarias | Reglas de la sección 2 |
| Integración | Éxito y cada error |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Autorización e inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
