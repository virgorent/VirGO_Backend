# Plan — 029 POST /venues/:id/publish

| Campo | Valor |
|---|---|
| Módulo | `029-post-venues-id-publish` |
| Endpoint | `POST /api/v1/venues/:id/publish` y `POST /api/v1/venues/:id/unpublish` |
| Versión | 1.0.0 |
| Estado | Aprobado por Móvil/producto; implementación en curso |
| Fecha | 2026-11-05 |
| Grupo | Gestión de salones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.5 |
| Consumido por Móvil | `022-propietario-registrar-salon` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `POST` | `/api/v1/venues/:id/publish` | Rol owner | 200 | 401, 404, 409, 429, 500 |
| `POST` | `/api/v1/venues/:id/unpublish` | Rol owner | 200 | 401, 404, 409, 429, 500 |

El cuerpo exacto se toma de `API-HANDOFF.md` §9.5. Los errores siguen el Art. IV.3 (Problem Details), no el formato propuesto en ese documento.

## 2. Reglas

- Solo el rol `owner` y solo sobre sus salones.
- `unpublish` hace la transición `published → draft`; llamar sobre un salón que no está publicado devuelve 409.
- Ni `publish` ni `unpublish` aceptan `status=deleted`.
- Publicar fija `publishedAt` UTC; despublicar conserva `publishedAt`. `GET /venues/mine` lo devuelve para que Móvil distinga `draft` nuevo de salón pausado.
- Despublicar no toca cotizaciones abiertas.
- Ambas transiciones invalidan la lista del dueño, detalle y versión del catálogo.

## 3. Datos

Campos vigentes en `VirGo-Database/src/catalog`. La columna «Máx. propuesto» depende de `VirGo-Database` `001` P-05.

### `venues`

| Campo | Tipo | Req. | Máx. propuesto |
|---|---|---|---|
| `_id` | string | ✅ | — |
| `ownerId` | string | ✅ | — |
| `name` | string | ✅ | 100 |
| `shortName` | string | ✅ | 20 |
| `description` | string | ✅ | 2000 |
| `address` | string | ✅ | 200 |
| `zone` | string, enum: Norte, Sur, Centro, Oriente, Poniente | ✅ | — |
| `location` | object | ✅ | — |
| `capacity` | int | ✅ | — |
| `price` | object | ✅ | — |
| `amenities` | array | ✅ | — |
| `services` | array | ✅ | — |
| `photos` | array | ✅ | — |
| `setups` | object | ➖ | — |
| `floorPlanUrl` | string | ➖ | 500 |
| `tour360Url` | string | ➖ | 500 |
| `categories` | array | ✅ | — |
| `rating` | object | ✅ | — |
| `verified` | bool | ✅ | — |
| `status` | string, enum: draft, review, published, deleted | ✅ | — |
| `publishedAt` | date | ➖ | — |
| `deletedAt` | date | ➖ | — |
| `allies` | array | ✅ | — |
| `createdAt` | date | ✅ | — |
| `updatedAt` | date | ✅ | — |

## 4. Estrategia de pruebas

| Tipo | Casos |
|---|---|
| Unitarias | Reglas de la sección 2 |
| Integración | Éxito y cada error |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Autorización e inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
