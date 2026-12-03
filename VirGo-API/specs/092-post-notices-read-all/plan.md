# Plan — 092 POST /notices/read-all

| Campo | Valor |
|---|---|
| Módulo | `092-post-notices-read-all` |
| Endpoint | `POST /api/v1/notices/read-all` |
| Versión | 1.0.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-11-05 |
| Grupo | Notificaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.14 |
| Consumido por Móvil | `020-comunicacion` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `POST` | `/api/v1/notices/read-all` | Bearer JWT, roles `client`, `owner`, `provider` | 200 | 401, 429, 500 |

Sin cuerpo de solicitud. Responde `{ "updatedCount": 0 }` (o el total actualizado), y la operación es segura de repetir. Los errores siguen Problem Details.

## 2. Reglas

- Solo roles `client`, `owner` y `provider`; actualizar exclusivamente por claim `sub` y `read=false`.
- Para cada aviso actualizado fijar `read=true` y `readAt=UTC now`; conservar fechas de lectura existentes.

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
| `readAt` | date, opcional | — | Se fija al marcar leído; compatible con `NoticeDto`. |

## 4. Estrategia de pruebas

| Tipo | Casos |
|---|---|
| Unitarias | Reglas de la sección 2 |
| Integración | Éxito y cada error |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Autorización e inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
