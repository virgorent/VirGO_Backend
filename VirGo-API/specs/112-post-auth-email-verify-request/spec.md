# Spec — 112 POST /auth/email/verify/request

| Campo | Valor |
|---|---|
| Módulo | `112-post-auth-email-verify-request` |
| Endpoint | `POST /api/v1/auth/email/verify/request` |
| Versión | 0.1.0 |
| Estado | Aprobado por ccabrera-dev8 (2026-12-03, «Sí, hazlo»); la revisión de Karasu va en el PR |
| Fecha | 2026-12-03 |
| Constitución | v1.2.0 ratificada |
| Complementa | `014-post-auth-email-verify` |
| Consumido por Móvil | `045-verificar-correo` (Perfil → «Sin verificar») |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

El registro ya manda un código de 6 dígitos que vence en 15 minutos, y `POST /auth/email/verify` lo valida. Pero si el código vence o la persona elige «Hacerlo después», no hay forma de pedir otro. En producción, la app abre la verificación desde Perfil y no llega nada.

Objetivo: una ruta pública que mande un código nuevo, sin revelar si la cuenta existe y sin permitir reenvíos en ráfaga.

## 2. Contrato

`POST /api/v1/auth/email/verify/request` — anónimo, con cuerpo `{ "email": "ana@correo.mx" }`.

| Caso | Respuesta |
|---|---|
| Correo con formato válido (exista o no la cuenta) | `204` sin cuerpo |
| Correo vacío, de más de 150 caracteres o con formato inválido | `400` Problem Details con `errors.email` |

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Si la cuenta existe y no está verificada, genera un código nuevo de 6 dígitos que vence en 15 minutos. Reemplaza al anterior y manda el correo con la plantilla `email-verification`. |
| RF-02 | Si la cuenta no existe o ya está verificada, no manda nada y responde igual (`204`). |
| RF-03 | Si ya se mandó un código hace menos de 1 minuto, no manda otro y responde igual (`204`). |
| RF-04 | El correo se compara sin espacios y en minúsculas. |

## 4. Requerimientos no funcionales

- **Seguridad:** la respuesta y el tiempo no dependen de si la cuenta existe. El código se guarda como SHA-256, igual que en `011` y `014`. Aplica el límite global por IP de `RateLimiting`.
- **Costo:** sin infraestructura nueva; reutiliza la cola de correos (`903`).

## 5. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una cuenta sin verificar, **cuando** pide un código, **entonces** recibe `204` y se encola un correo `email-verification` con un código de 6 dígitos. |
| CA-02 | **Dado** un correo inexistente o una cuenta ya verificada, **cuando** pide un código, **entonces** recibe `204` y no se encola nada. |
| CA-03 | **Dado** un código pedido hace 30 segundos, **cuando** se pide otro, **entonces** no se encola; a los 61 segundos sí. |
| CA-04 | **Dado** un correo con formato inválido, **cuando** pide un código, **entonces** recibe `400` con `errors.email`. |

## 6. Fuera de alcance

- Obligar a verificar el correo para iniciar sesión (decisión de producto pendiente, `014` P-01).
- Un límite por correo distinto del enfriamiento de 1 minuto.
