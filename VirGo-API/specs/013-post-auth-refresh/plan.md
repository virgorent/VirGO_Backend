# Plan — 013 POST /auth/refresh

| Campo | Valor |
|---|---|
| Módulo | `013-post-auth-refresh` |
| Endpoint | `POST /api/v1/auth/refresh` |
| Versión | 1.0.0 |
| Estado | Aprobado por producto y Móvil; implementación en curso |
| Fecha | 2026-11-05 |
| Grupo | Renovar sesión |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.2 |
| Consumido por Móvil | `003-iniciar-sesion` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `POST` | `/api/v1/auth/refresh` | Público (refresh token en body) | 200 | 400, 401, 429, 500 |

El cuerpo exacto se toma de `API-HANDOFF.md` §9.2. Los errores siguen el Art. IV.3 (Problem Details), no el formato propuesto en ese documento.

## 2. Reglas

- Body: `refreshToken` obligatorio, 1–128 caracteres; sin bearer token.
- Guardar solo el hash SHA-256 codificado Base64Url.
- Cada refresh válido cambia el token, mantiene el mismo `sid` y mueve `expiresAt` a `now + 30 días` y `purgeAt` a `expiresAt + 7 días`.
- Si el hash está en `usedTokenHashes`, borrar la sesión completa y responder 401 (replay detection incluso ante dos llamadas concurrentes).
- Si el token actual está vencido o no existe, responder 401 sin revelar la causa.
- Se usa el limitador global vigente (`RateLimiting:PermitLimit`/`WindowSeconds`) y `Retry-After` en 429.

## 3. Datos

Campos vigentes en `VirGo-Database/src/catalog`. La columna «Máx. propuesto» depende de `VirGo-Database` `001` P-05.

### `sessions`

| Campo | Tipo | Req. | Máx. propuesto |
|---|---|---|---|
| `_id` | string | ✅ | — |
| `userId` | string | ✅ | — |
| `tokenHash` | string | ✅ | 88 |
| `usedTokenHashes` | array de string | ➖ | cada hash 88 |
| `createdAt` | date | ✅ | — |
| `expiresAt` | date | ✅ | — |
| `purgeAt` | date | ✅ | — |

## 4. Estrategia de pruebas

| Tipo | Casos |
|---|---|
| Unitarias | Reglas de la sección 2 |
| Integración | Éxito y cada error |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Ruta pública sin Authorization; longitud 128/129; rotación y replay; inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
