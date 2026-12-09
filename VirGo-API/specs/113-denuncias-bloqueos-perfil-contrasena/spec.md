# Spec — 113 Denuncias, bloqueos, editar perfil y cambiar contraseña

| Campo | Valor |
|---|---|
| Módulo | `113-denuncias-bloqueos-perfil-contrasena` |
| Endpoints | `POST /reports`, `GET/POST /blocks`, `DELETE /blocks/{userId}`, `PATCH /users/me`, `POST /auth/password/change` |
| Versión | 0.1.0 |
| Estado | Aprobado por ccabrera-dev8 en chat (2026-12-09); la revisión técnica va en el PR |
| Fecha | 2026-12-09 |
| Constitución | v1.2.0 ratificada |
| Complementa | `084`–`089` (chat), `011` (recuperar contraseña), `016` (perfil) |
| Consumido por Móvil | 0.3.4 (denunciar y bloquear desde chat, reseñas y detalles; editar perfil; cambiar contraseña) |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Google Play exige que una app con contenido de usuarios (chat, reseñas, fichas) permita **denunciar** ese contenido y **bloquear** a otras personas. Además, hoy no existe forma de **editar el nombre o teléfono** ni de **cambiar la contraseña** con sesión iniciada.

Objetivo: cuatro capacidades pequeñas, sin infraestructura nueva, que la app 0.3.4 consume.

## 2. Contrato

Todas requieren sesión (`401` sin token). Los errores de validación son Problem Details `400` con `errors.<campo>`.

| Ruta | Cuerpo | Respuesta |
|---|---|---|
| `POST /api/v1/reports` | `{ targetType: user\|message\|review\|venue\|provider, targetId: uuid, reason: spam\|inappropriate\|harassment\|fraud\|other, details?: ≤500 }` | `201 { id }`. La misma persona denunciando el mismo objetivo devuelve la denuncia existente. `targetType=user`: `404` si no existe, `400` si es uno mismo. |
| `POST /api/v1/blocks` | `{ userId: uuid }` | `204` idempotente; `400` si es uno mismo o no es UUID; `404` si no existe. |
| `DELETE /api/v1/blocks/{userId}` | — | `204` siempre. |
| `GET /api/v1/blocks` | — | `200 { data: [{ userId, name, blockedAt }] }`, más reciente primero. |
| `PATCH /api/v1/users/me` | `{ name?: 1–100, phone?: 1–16 }` | `200` con la misma vista de `GET /users/me`. Lo que no se manda se conserva. |
| `POST /api/v1/auth/password/change` | `{ currentPassword, newPassword: 8–128 }` | `204`. `400 errors.currentPassword` si no coincide; `400 errors.newPassword` si es inválida o igual a la actual; `429` tras 5 intentos fallidos (15 min). |

Cambios en rutas existentes:

- `POST /conversations` y `POST /conversations/{id}/messages` responden `403` «No puedes enviar mensajes a esta persona.» si cualquiera de los dos bloqueó al otro.
- `GET /conversations` y `GET /conversations/{id}` agregan `otherUserId` (la otra persona del chat), para bloquearla o denunciarla.

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Cualquier rol puede denunciar. La denuncia se guarda en `reports` con estado `open`; no se notifica a la persona denunciada. |
| RF-02 | Un bloqueo en cualquier sentido impide iniciar conversación y mandar mensajes; no se revela quién bloqueó a quién. |
| RF-03 | Desbloquear restablece el chat existente. |
| RF-04 | Editar perfil recorta espacios y aplica la moderación de texto (`104`) al nombre. El correo y el rol no se editan. |
| RF-05 | Cambiar contraseña verifica la actual, cuenta fallos como el login (5 intentos → 15 min) y cierra **todas** las sesiones. |
| RF-06 | El borrado de cuenta (`018`) elimina las denuncias que hizo la persona y los bloqueos que hizo o recibió. |

## 4. Requerimientos no funcionales

- **Seguridad:** solo la persona autenticada actúa sobre lo suyo; contraseñas con el hasher actual; sin datos sensibles en respuestas.
- **Datos:** colecciones `reports` (único por persona+objetivo) y `blocks` (único por persona+bloqueado; índice por `blockedUserId`), con validadores en `db/schema` generados desde `VirGo-Database`.
- **Costo:** sin infraestructura nueva.

## 5. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** cualquier rol, **cuando** denuncia a una persona dos veces, **entonces** recibe `201` con el mismo `id`. |
| CA-02 | **Dado** un bloqueo de la dueña al cliente, **cuando** cualquiera de los dos escribe o se intenta iniciar chat, **entonces** recibe `403`; al desbloquear vuelve a `201`. |
| CA-03 | **Dado** `PATCH /users/me` con solo `name`, **entonces** el teléfono y el correo no cambian. |
| CA-04 | **Dado** un cambio de contraseña correcto, **entonces** el refresh anterior y la contraseña anterior dejan de servir y la nueva sí. |
| CA-05 | **Dado** 5 contraseñas actuales incorrectas, **entonces** el siguiente intento recibe `429`. |

## 6. Fuera de alcance

Panel de moderación para revisar denuncias (se consultan en MongoDB), ocultar automáticamente contenido denunciado, cambio de correo.
