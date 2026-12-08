# Plan — 072 GET /venues/:id/reviews

| Campo | Valor |
|---|---|
| Módulo | `072-get-venues-id-reviews` |
| Endpoint | `GET /api/v1/venues/:id/reviews` |
| Versión | 1.0.0 |
| Estado | Aprobado por usuario (2026-12-07) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `006-detalle-salon`, `025-propietario-herramientas` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `GET` | `/api/v1/venues/:id/reviews?page=&pageSize=` | Público | 200 | 400, 404, 429, 500 |

Contrato cotejado con `VirGO_Movil` PR #54, `OwnerToolsApi.reviews()` y `VenueReviewsDto`:

```json
{"rating":4.6,"count":12,"data":[{"id":"uuid","authorName":"Ana T.","stars":5,"text":"Todo excelente","createdAt":"2027-05-20T18:00:00Z","reply":{"text":"¡Gracias!","at":"2027-05-21T12:00:00Z"}}],"page":{"number":1,"size":100,"hasMore":false}}
```

Endpoint público; query opcional `page`/`pageSize` de spec 103 (ambos omitidos por la app, default 1/100). Reutilizar `IReviewReader` para `targetType=venue`; validar que el salón exista y esté publicado. `rating`/`count` vienen de `venues.rating` y son agregados completos; `data` devuelve hasta 100 reseñas ordenadas por `createdAt` descendente con DTO público sin `authorId`. Respuesta agrega `page:{number,size,hasMore}`; la app ignora claves desconocidas. 400 parámetros inválidos; 404 UUID/salón inválido o no publicado. Errores RFC9457 Problem Details.

## Constitution Check

| Artículo | Estado | Evidencia de diseño |
|---|---|---|
| IV Contrato | ✅ | JSON `camelCase`, respuesta acordada con Móvil, errores Problem Details |
| V Seguridad | ✅ | Lectura pública solo de venue publicado; no exponer `authorId` |
| VI Pruebas | ✅ | Unit/integration/security/contract/mutation/smoke en estrategia |
| VII Costo | ✅ | Reutiliza MongoDB y `IReviewReader`, sin servicios nuevos |
| X Persistencia | ✅ | Schema/índices existentes; sin DDL |

## 2. Reglas

- Solo reseñas `targetType=venue` para el salón solicitado; no filtrar reseñas de otros destinos.
- Mantener compatibilidad con `IReviewReader` y su orden newest-first; el agregado `rating.average/count` no se recalcula en el GET.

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
| Unitarias | Mapping `PublicReview` → DTO móvil |
| Integración | JSON rating/count/data; salón publicado/vacío/ausente; respuesta y orden newest-first |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Acceso público; no exponer `authorId`; inyección de operadores en path |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
