# Spec — 013 POST /auth/refresh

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
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Mantener la sesión abierta en el dispositivo sin pedir la contraseña. Este spec cubre solo `POST /api/v1/auth/refresh`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Recibe `{ "refreshToken": "…" }` sin `Authorization`; responde con el mismo contrato de login: `accessToken`, `tokenType`, `expiresIn`, `refreshToken`, `refreshTokenExpiresAt` y `user`. |
| RF-02 | Rechaza tokens inexistentes, vencidos o revocados con 401 Problem Details. |
| RF-03 | Rota el refresh token en cada uso, conserva solo hashes y extiende `expiresAt` 30 días desde cada renovación exitosa. |
| RF-04 | Si se vuelve a presentar un hash ya rotado, revoca la sesión completa (replay detection). |
| RF-05 | Campo `refreshToken` ausente/vacío o mayor a 128 caracteres responde 400 Problem Details. |
| RF-06 | Usa el rate limiter global configurado en `RateLimiting`; 429 incluye `Retry-After`. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una sesión vigente, **cuando** llama a `POST /api/v1/auth/refresh` con datos válidos, **entonces** recibe 200. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un `refreshToken` ausente/vacío o mayor a 128 caracteres, **cuando** se envía, **entonces** recibe 400 Problem Details, nunca 500. |
| CA-04 | **Dado** un refresh token válido, **cuando** se renueva, **entonces** el token cambia, la sesión mantiene el `sid`, la expiración se desliza 30 días y el access JWT sirve. |
| CA-05 | **Dado** un token ya utilizado, **cuando** se reutiliza, **entonces** recibe 401 y la sesión completa queda revocada, incluido el token más reciente. |
| CA-06 | **Dado** que logout o borrado de cuenta eliminó la sesión, **cuando** se intenta renovar, **entonces** recibe 401. |
| CA-07 | **Dado** un refresh inválido/vencido o una sesión borrada, **cuando** se solicita, **entonces** recibe 401 Problem Details. |

## 5. Fuera de alcance

- Otros endpoints del grupo Renovar sesión.
- Procesar pagos; no forma parte de la sesión.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Sin preguntas abiertas | — |
