# Plan — 113 Verificación en dos pasos por correo (MFA)

| Campo | Valor |
|---|---|
| Spec | [spec.md](spec.md) |
| Fecha | 2026-12-09 |

## Diseño

- **Dominio:** `User.MfaEnabled`; `IUserRepository.SetMfaEnabledAsync`.
- **Aplicación (`Auth/Mfa.cs`):**
  - `MfaChallenge` e `IMfaChallengeRepository` (reemplazar, buscar por hash del token o por usuario y propósito, sumar intento atómico, renovar código condicionado a reenvíos y enfriamiento, borrar).
  - `SessionIssuer`: crea la sesión y los tokens; lo usan `LoginHandler` y `MfaHandler`.
  - `MfaHandler`: `StartLoginAsync`, `VerifyAsync`, `ResendAsync`, `StartEnableAsync`, `ConfirmEnableAsync`, `DisableAsync`.
  - `LoginHandler`: si `user.MfaEnabled`, devuelve `LoginOutcome.Mfa` en lugar de tokens.
- **Infraestructura:** `InMemoryMfaChallengeRepository` y `MongoMfaChallengeRepository` (`mfaChallenges`); el borrado de cuenta incluye la colección.
- **API:** `AuthController` (`login`, `mfa/verify`, `mfa/resend`) y `UsersController` (`me/mfa/enable|confirm|disable`, `mfaEnabled` en `me`).
- **Correo:** plantilla `mfa-code` en `EmailTemplates`; la entrega sigue por la cola (`903`).
- **Esquema:** `db/schema/mfaChallenges.json`, `users.mfaEnabled`; espejo en `VirGo-Database` (catálogo, índices, DEMO y pruebas).

## Decisiones

| ID | Decisión | Motivo |
|---|---|---|
| ADR-57 | MFA opcional (opt-in) | La app 0.3.2 en Play no tiene la pantalla del código. |
| ADR-58 | Colección propia `mfaChallenges` en vez de `passwordResets` | `passwordResets` tiene índice único por `userId`: un reto de MFA borraría un código de recuperación pendiente. |
| ADR-59 | `mfaToken` opaco de 32 bytes aleatorios; se guarda solo su SHA-256 | Si se filtra la base, los retos no se pueden usar. |
| ADR-60 | Desactivar pide la contraseña | Un token de acceso robado no basta para quitar la protección. |

## Riesgos

- **Fuerza bruta del código:** 5 intentos por reto, 3 reenvíos, límite global por IP; probabilidad de acierto ≈ 20/1,000,000 por inicio de sesión.
- **Correo comprometido:** fuera de alcance; MFA por correo protege contra contraseñas filtradas, no contra un correo tomado.
- **Despliegue:** crear `mfaChallenges` y actualizar el validador de `users` antes de que alguien active MFA.
