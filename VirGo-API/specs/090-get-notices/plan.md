# Plan — 090 GET /notices

| Campo | Valor |
|---|---|
| Módulo | `090-get-notices` |
| Endpoint | `GET /api/v1/notices` |
| Versión | 1.0.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-11-05 |
| Grupo | Notificaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.14 |
| Consumido por Móvil | `005-explorar-salones`, `020-comunicacion` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `GET` | `/api/v1/notices` | Bearer JWT, roles `client`, `owner`, `provider` | 200 | 400, 401, 429, 500 |

Respuesta: `{ "data": [{ "id": "<uuid>", "type": "booking", "title": "...", "body": "...", "readAt": null, "createdAt": "<UTC ISO-8601>" }], "page": { "number": 1, "size": 100, "hasMore": false } }`. `data` coincide con `NoticesResponseDto`; `kind` se serializa como `type`, y `readAt` nulo indica no leído. La app ignora `page`. Los errores siguen Problem Details.

## 2. Reglas

- Acceso para `client`, `owner` y `provider`; `userId` siempre se limita al claim `sub`.
- Paginación del spec 103: `page` 1–500 (predeterminado 1), `pageSize` 1–100 (predeterminado 100), orden `createdAt` descendente y `_id` ascendente como desempate; leer `pageSize + 1` para `hasMore`.
- `kind` del documento se mapea a `type` del DTO móvil. `readAt` es ISO-8601 UTC o `null`; al marcar un aviso, se persiste el instante de lectura como propiedad opcional del documento (el validador actual permite propiedades adicionales). Para documentos históricos con `read=true` sin `readAt`, se serializa `createdAt` como respaldo para que la app no los muestre como no leídos.
- Se borran solos a los 90 días mediante TTL.

## 3. Datos

Campos vigentes en `VirGo-Database/src/catalog`. La columna «Máx. propuesto» depende de `VirGo-Database` `001` P-05.

### `notices`

| Campo | Tipo | Req. | Máx. propuesto |
|---|---|---|---|
| `_id` | string | ✅ | — |
| `userId` | string | ✅ | — |
| `kind` | string, enum: booking, payment, cancellation, quote, message, reminder | ✅ | — |
| `title` | string | ✅ | 150 |
| `body` | string | ✅ | 500 |
| `link` | string | ✅ | 500 |
| `read` | bool | ✅ | — |
| `createdAt` | date | ✅ | — |
| `purgeAt` | date | ✅ | — |
| `readAt` | date, opcional | — | Se agrega al marcar leído; compatible con `NoticeDto`. |

## 4. Estrategia de pruebas

| Tipo | Casos |
|---|---|
| Unitarias | Reglas de la sección 2 |
| Integración | Éxito y cada error |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Autorización e inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
