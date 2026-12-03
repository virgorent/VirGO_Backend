# Verificación — 112 POST /auth/email/verify/request

| Campo | Valor |
|---|---|
| Fecha | 2026-12-03 |
| Rama | `feat/045-email-verify-request` |

| Criterio | Evidencia | Resultado |
|---|---|---|
| CA-01 | `EmailVerificationResendTests.UnverifiedAccountGetsAVerificationEmail` | ✅ |
| CA-02 | `EmailVerificationResendTests.UnknownOrVerifiedAccountsGetNothing` | ✅ |
| CA-03 | `EmailVerificationResendTests.SecondRequestWithinAMinuteIsIgnored` | ✅ |
| CA-04 | `AuthTests.EmailVerifyRequestDoesNotRevealWhetherEmailExists` | ✅ |

Local (`dotnet build -warnaserror` y `dotnet test`): unitarias 163/163, integración 291 (3 omitidas, ya existentes), contrato 24/24 y seguridad 38/38.

Pendiente: revisión del PR y despliegue (`develop → release → main`).
