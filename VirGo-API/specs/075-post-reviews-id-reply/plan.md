# Plan — 075 POST /reviews/:id/reply

| Campo | Valor |
|---|---|
| Módulo | `075-post-reviews-id-reply` |
| Endpoint | `POST /api/v1/reviews/:id/reply` |
| Versión | 1.0.0 |
| Estado | Aprobado por usuario (2026-12-07) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `025-propietario-herramientas`, `029-proveedor-resenas-estadisticas` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `POST` | `/api/v1/reviews/:id/reply` | Sí (`owner` para venue; `provider` para provider) | 200 | 400, 401, 403, 404, 429, 500 |

Contrato cotejado con PR #54 `OwnerToolsApi.reply()`/`ReplyReviewDto`: body `{ "text": "¡Gracias!" }`; response `ReviewDto` con `reply: { "text": "¡Gracias!", "at": "2027-05-21T12:00:00Z" }`. `text` máximo 1000 chars. Owner responde solo a su venue; provider responde solo a su perfil y únicamente a reseñas `targetType=provider`, según la aclaración de Cesar. La acción crea o reemplaza `reply`, con timestamp UTC. Errores RFC9457/Problem Details, 403/404 para destino ajeno/inexistente y 400 por campo.

## Constitution Check

| Artículo | Estado | Evidencia de diseño |
|---|---|---|
| IV Contrato | ✅ | Body/ReviewDto cotejado con Móvil; errores Problem Details |
| V Seguridad | ✅ | Roles owner/provider y propiedad por `targetType`/destino |
| VI Pruebas | ✅ | Unit/integration/security/contract/schema/mutation/smoke |
| VII Costo | ✅ | MongoDB existente, sin proveedor externo |
| X Persistencia | ✅ | Actualiza el subdocumento `reviews.reply`; sin DDL |

## 2. Reglas

- Venue review: actor `owner`, dueño del salón referenciado por la reseña.
- Provider review: actor `provider`, dueño del perfil referenciado; el target debe ser de tipo `provider`.
- Guardar `reply.text` y `reply.at` en el documento de reseña; no modificar `stars`, `text` o rating agregado.
- Una segunda respuesta reemplaza la anterior y retorna 200.

## 3. Datos

Campos vigentes en `VirGo-Database/src/catalog`. La columna «Máx. propuesto» depende de `VirGo-Database` `001` P-05.

### `reviews`

| Campo | Tipo | Req. | Máx. propuesto |
|---|---|---|---|
| `_id` | string | ✅ | — |
| `targetType` | string, enum: venue, provider | ✅ | — |
| `targetId` | string | ✅ | — |
| `authorId` | string | ✅ | — |
| `authorName` | string | ✅ | 100 |
| `stars` | int | ✅ | — |
| `text` | string | ✅ | 1000 |
| `bookingId` | string | ➖ | — |
| `reply` | object | ➖ | — |
| `createdAt` | date | ✅ | — |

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
| `status` | string, enum: draft, review, published | ✅ | — |
| `allies` | array | ✅ | — |
| `createdAt` | date | ✅ | — |
| `updatedAt` | date | ✅ | — |

### `providers`

| Campo | Tipo | Req. | Máx. propuesto |
|---|---|---|---|
| `_id` | string | ✅ | — |
| `userId` | string | ✅ | — |
| `businessName` | string | ✅ | 100 |
| `category` | string, enum: Banquete, Fotografía, Video, Música, Flores, Pastelería, Mobiliario, Animación, Maquillaje | ✅ | — |
| `description` | string | ✅ | 2000 |
| `basePrice` | decimal | ✅ | — |
| `zones` | array | ✅ | — |
| `packages` | array | ✅ | — |
| `gallery` | array | ✅ | — |
| `coverUrl` | string | ➖ | 500 |
| `rating` | object | ✅ | — |
| `status` | string, enum: draft, published | ✅ | — |
| `createdAt` | date | ✅ | — |
| `updatedAt` | date | ✅ | — |

## 4. Estrategia de pruebas

| Tipo | Casos |
|---|---|
| Unitarias | Reglas de la sección 2 |
| Integración | Éxito y cada error |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Owner/provider correcto, destino ajeno, texto 1000/1001/1500 e inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
