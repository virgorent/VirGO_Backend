# Spec — 113 Verificación en dos pasos por correo (MFA)

| Campo | Valor |
|---|---|
| Módulo | `113-auth-mfa-correo` |
| Endpoints | `POST /api/v1/auth/login` (cambia), `POST /api/v1/auth/mfa/verify`, `POST /api/v1/auth/mfa/resend`, `POST /api/v1/users/me/mfa/enable`, `POST /api/v1/users/me/mfa/confirm`, `POST /api/v1/users/me/mfa/disable`, `GET /api/v1/users/me` (cambia) |
| Versión | 0.1.0 |
| Estado | Aprobado por Karasu (2026-12-08) |
| Fecha | 2026-12-09 |
| Constitución | v1.2.0 ratificada |
| Complementa | `003-auth-login`, `006-users-me`, `903-correo-ses` |
| Consumido por Móvil | Pantalla del código y ajuste en Perfil (spec de Móvil aparte) |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

La auditoría DevSecOps (`auditorias/backend.md` y `auditorias/movil.md`) marca **MFA** como control faltante. Con solo correo y contraseña, quien obtenga la contraseña entra a la cuenta.

Objetivo: un segundo paso opcional con un código de 6 dígitos enviado al correo. Es **opcional (opt-in)** para que la app 0.3.2 que ya está en Play siga funcionando: mientras una cuenta no lo active, el inicio de sesión no cambia. Cierra el control «MFA» de las auditorías.

## 2. Contrato

### 2.1 `POST /api/v1/auth/login` (anónimo)

| Caso | Respuesta |
|---|---|
| Credenciales correctas, MFA **inactivo** | `200` con la respuesta de siempre más `"mfaRequired": false` |
| Credenciales correctas, MFA **activo** | `200` `{ "mfaRequired": true, "mfaToken": "<43 caracteres base64url>", "expiresInSeconds": 600 }`, **sin** tokens; se envía el código al correo |
| Credenciales incorrectas / bloqueo | Sin cambios (`401` / `429`) |

### 2.2 `POST /api/v1/auth/mfa/verify` (anónimo) — `{ "mfaToken": "…", "code": "123456" }`

| Caso | Respuesta |
|---|---|
| Código correcto | `200` con la misma respuesta de un login completo (`mfaRequired: false`, `accessToken`, `tokenType`, `expiresIn`, `refreshToken`, `refreshTokenExpiresAt`, `user`) |
| Código incorrecto | `400` Problem Details con `errors.code = ["El código no es válido."]` |
| Quinto intento fallido | `429` Problem Details, `title` = «Demasiados intentos. Inicia sesión de nuevo.»; el reto se invalida |
| `mfaToken` desconocido, vencido o ya usado | `401` Problem Details |
| `mfaToken` vacío o código que no son 6 dígitos | `400` con `errors.mfaToken` / `errors.code` |

### 2.3 `POST /api/v1/auth/mfa/resend` (anónimo) — `{ "mfaToken": "…" }`

| Caso | Respuesta |
|---|---|
| Reenvío permitido | `202`; código nuevo, vence en 10 minutos; el anterior deja de servir |
| Menos de 60 s desde el último envío, o ya hubo 3 reenvíos | `429` con `Retry-After: 60` |
| `mfaToken` desconocido o vencido | `401` |

### 2.4 Ajustes de la cuenta (requieren `Authorization: Bearer`)

| Ruta | Cuerpo | Respuesta |
|---|---|---|
| `POST /users/me/mfa/enable` | — | `202` y envía un código; `429` si se pidió otro hace menos de 60 s |
| `POST /users/me/mfa/confirm` | `{ "code": "123456" }` | `204` y `mfaEnabled = true`; `400` `errors.code` si no es válido o venció; `429` al quinto fallo |
| `POST /users/me/mfa/disable` | `{ "password": "…" }` | `204` y `mfaEnabled = false`; `400` `errors.password` si la contraseña no es correcta |
| `GET /users/me` | — | Agrega `"mfaEnabled": true/false` |

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | `users.mfaEnabled` (booleano, opcional, `false` por omisión). |
| RF-02 | Con MFA activo, el login valida la contraseña y, si es correcta, crea un reto y manda el código; no entrega tokens. Con contraseña incorrecta no se crea reto ni se envía correo. |
| RF-03 | El código es de 6 dígitos aleatorios criptográficos, vence en 10 minutos, se usa una sola vez y admite 5 intentos. |
| RF-04 | Un reto por usuario y propósito (`login`, `enable`): uno nuevo reemplaza al anterior. |
| RF-05 | Reenvío: máximo 1 por minuto y 3 por reto. |
| RF-06 | Activar exige confirmar un código enviado al correo; desactivar exige la contraseña. |
| RF-07 | Correo con la plantilla `mfa-code`: «Tu código de acceso a VirGo es 123456. Vence en 10 minutos. Si no fuiste tú, cambia tu contraseña.» |
| RF-08 | Borrar la cuenta (`018`) borra también sus retos. |

## 4. Requerimientos no funcionales

- **Seguridad:** solo se guardan hashes SHA-256 del `mfaToken` y del código (el código con el id del reto como sal). Comparación en tiempo constante. El código y el token nunca se registran en bitácoras. Aplica el límite global por IP de `RateLimiting`.
- **Datos:** colección nueva `mfaChallenges` con validador estricto, índice TTL en `expiresAt` e índices únicos en `tokenHash` y `(userId, purpose)`. Se crea con `db/tools/apply_schema.py --apply` (o el catálogo de `VirGo-Database`) antes del despliegue.
- **Compatibilidad:** la app 0.3.2 ignora `mfaRequired` y no puede activar MFA, así que no se ve afectada.
- **Costo:** sin infraestructura nueva; usa la cola de correos (`903`).

## 5. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** MFA inactivo, **cuando** inicia sesión, **entonces** recibe tokens y `mfaRequired: false`. |
| CA-02 | **Dado** MFA activo, **cuando** inicia sesión, **entonces** recibe `mfaRequired: true`, `mfaToken`, `expiresInSeconds: 600`, sin tokens, y se encola un correo `mfa-code`. |
| CA-03 | **Dado** un reto, **cuando** envía el código correcto, **entonces** recibe tokens; reutilizar el mismo `mfaToken` da `401`. |
| CA-04 | **Dado** un reto, **cuando** envía un código incorrecto, **entonces** recibe `400` `errors.code`; al quinto, `429` y el reto se invalida. |
| CA-05 | **Dado** un reto vencido o un token desconocido, **cuando** verifica, **entonces** recibe `401`. |
| CA-06 | **Dado** un reto recién creado, **cuando** pide reenvío, **entonces** recibe `429`; a los 61 s, `202`; tras 3 reenvíos, `429`. |
| CA-07 | **Dado** un usuario autenticado, **cuando** activa y confirma con el código, **entonces** `GET /users/me` muestra `mfaEnabled: true`. |
| CA-08 | **Dado** MFA activo, **cuando** desactiva con contraseña incorrecta, **entonces** `400` `errors.password`; con la correcta, `204` y el login vuelve a entregar tokens. |
| CA-09 | **Dado** un usuario sin token, **cuando** llama a `/users/me/mfa/*`, **entonces** recibe `401`. |

## 6. Fuera de alcance

- MFA obligatorio para todos o por rol.
- Apps autenticadoras (TOTP), SMS, llaves de seguridad o códigos de respaldo.
- Recordar el dispositivo.

## 7. Preguntas abiertas

| ID | Pregunta | Responsable |
|---|---|---|
| P-01 | ¿Se vuelve obligatorio para dueños y proveedores cuando la app lo soporte? | Karasu |
