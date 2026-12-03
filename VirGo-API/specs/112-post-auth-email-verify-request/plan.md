# Plan — 112 POST /auth/email/verify/request

| Campo | Valor |
|---|---|
| Spec | [spec.md](spec.md) |
| Fecha | 2026-12-03 |

## Diseño

- `PasswordRecoveryHandler.ResendVerificationAsync(email)`:
  - Busca la cuenta. Si no existe o ya está verificada, termina sin hacer nada.
  - Lee el código vigente de `email-verification`. Si se emitió hace menos de 1 minuto, termina sin hacer nada.
  - En otro caso llama a `RequestAsync(email, EmailTemplates.EmailVerification)`, que ya genera el código, lo guarda con hash y encola el correo.
- La fecha de emisión se deduce de `ExpiresAt − 15 min`, así que no hace falta un campo nuevo en `password_resets`.
- `AuthController`: `[HttpPost("email/verify/request")] [AllowAnonymous]` valida el correo igual que `password/forgot` y responde `204`.
- DTO `EmailVerifyCodeRequest(string? Email)`.

## Riesgos

- **Enumeración de cuentas:** se mitiga con la misma respuesta para todos los casos (RF-02).
- **Abuso de envío:** se mitiga con el enfriamiento de 1 minuto y el límite global por IP.
