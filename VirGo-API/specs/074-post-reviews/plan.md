# Plan — 074 POST /reviews

| Campo | Valor |
|---|---|
| Módulo | `074-post-reviews` |
| Endpoint | `POST /api/v1/reviews` |
| Versión | 1.0.0 |
| Estado | Aprobado por usuario (2026-12-07) |
| Fecha | 2026-11-05 |
| Grupo | Reseñas |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.10 |
| Consumido por Móvil | `019-compartir-calificar` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `POST` | `/api/v1/reviews` | Sí (`client`) | 201 | 400, 401, 403, 404, 409, 429, 500 |

Contrato cotejado con PR #54 `CreateReviewDto`:

```json
{"targetType":"venue","targetId":"uuid","bookingId":"uuid","stars":5,"text":"Todo excelente"}
```

`targetType` es `venue`; `authorId`/`authorName` los resuelve el API. `bookingId` debe pertenecer al cliente, corresponder al mismo salón, tener estado `confirmed` y fecha estrictamente anterior a la fecha UTC actual. 403 si la reservación es ajena, 404 si no existe o el target no está disponible, 400 `errors.bookingId` si pertenece a otro salón, 409 si ya existe reseña o la reservación no es elegible. La respuesta 201 es `ReviewDto` (`id`, `authorName`, `stars`, `text`, `createdAt`, `reply`). Errores RFC9457/Problem Details con `errors` por campo y `traceId`.

## Constitution Check

| Artículo | Estado | Evidencia de diseño |
|---|---|---|
| IV Contrato | ✅ | Request/response móvil, Problem Details y campos validados |
| V Seguridad | ✅ | `authorId` del token; propiedad booking/target y rol client |
| VI Pruebas | ✅ | Unit/integration/security/concurrency/schema/contract/mutation/smoke |
| VII Costo | ✅ | MongoDB existente, sin proveedor externo |
| X Persistencia | ✅ | Índice único existente; no modificar schema/índices |

## 2. Reglas

- Una reseña por persona y destino.
- La reseña de un salón exige booking propio, venue coincidente, estado `confirmed` y fecha UTC transcurrida.
- `stars` int 1–5; `text` hasta 1000 caracteres conforme al móvil/schema.
- Autor solo desde claim `sub`; aplicar la elegibilidad aprobada en 074, no sintetizar estado `completed` que no existe en el schema.
- El índice único `targetType+targetId+authorId` garantiza 409 concurrente; no cambiar schema/índices.
- Guardar reseña y ajustar `venues.rating.average/count` de forma consistente, usando transacción o mecanismo atómico aprobado.
- El borrado de reseñas ejecutado por 018 recalcula el agregado de salones supervivientes e invalida su caché, sin cambiar el contrato del borrado.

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
| Unitarias | Reglas de la sección 2, cálculo de rating y elegibilidad |
| Integración | Éxito, duplicate/concurrency y purge/re-rating por borrado 018 |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Rol client, reserva propia/ajena, texto 1000/1001/1500, inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
