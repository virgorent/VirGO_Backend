# Plan — 091 PATCH /notices/:id/read

| Campo | Valor |
|---|---|
| Módulo | `091-patch-notices-id-read` |
| Endpoint | `PATCH /api/v1/notices/:id/read` |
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
| `PATCH` | `/api/v1/notices/{id}/read` | Bearer JWT, roles `client`, `owner`, `provider` | 200 | 401, 404, 429, 500 |

Sin cuerpo de solicitud. Responde `{ "id", "type", "title", "body", "readAt", "createdAt" }`; el cliente móvil determina lectura por `readAt != null`. Repetir la operación conserva el `readAt` original. Los errores siguen Problem Details.

## 2. Reglas

- Solo roles `client`, `owner` y `provider`; el filtro combina `id` con el claim `sub`.
- El primer marcado fija `read=true` y `readAt=UTC now`; no se reemplaza en llamadas repetidas.
- `readAt` se guarda como propiedad opcional del documento (el validador actual permite propiedades adicionales); para avisos históricos con `read=true` y sin `readAt`, la respuesta usa `createdAt` como respaldo para conservar el estado leído en Móvil.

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
