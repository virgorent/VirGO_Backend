# Verificación — 113 Verificación en dos pasos por correo (MFA)

| Campo | Valor |
|---|---|
| Fecha | 2026-12-09 |
| Rama | `feat/113-auth-mfa-correo` |

| Criterio | Evidencia | Resultado |
|---|---|---|
| CA-01 | `MfaHandlerTests.LoginWithoutMfaReturnsTokens`, `MfaTests.LoginWithoutMfaKeepsTheUsualResponse` | ✅ |
| CA-02 | `MfaHandlerTests.LoginWithMfaReturnsChallengeAndEmailsCodeWithoutTokens`, `MfaTests.EnableThenLoginRequiresTheEmailedCode` | ✅ |
| CA-03 | `MfaHandlerTests.CorrectCodeIssuesTokensOnlyOnce`, `MfaTests.EnableThenLoginRequiresTheEmailedCode` | ✅ |
| CA-04 | `MfaHandlerTests.WrongCodeIsRejectedAndFifthFailureInvalidatesTheChallenge`, `MfaTests.FiveWrongCodesInvalidateTheChallenge` | ✅ |
| CA-05 | `MfaHandlerTests.ExpiredOrUnknownTokenIsRejected`, `MfaTests.UnknownTokenAndMalformedRequestsAreRejected` | ✅ |
| CA-06 | `MfaHandlerTests.ResendWaitsAMinuteAndStopsAfterThree`, `MfaTests.ResendRightAwayIsThrottled` | ✅ |
| CA-07 | `MfaHandlerTests.EnableRequiresTheEmailedCode`, `MfaTests.EnableThenLoginRequiresTheEmailedCode` | ✅ |
| CA-08 | `MfaHandlerTests.DisableRequiresThePassword`, `MfaTests.DisableNeedsThePasswordAndRestoresNormalLogin` | ✅ |
| CA-09 | `MfaTests.MfaSettingsRequireAuthentication` | ✅ |

Local (`dotnet build -warnaserror` y `dotnet test -c Release`): unitarias 214 (213 al primer intento: `TextModerationTests.LongTextIsCheckedQuickly` superó su límite de tiempo con la máquina sin memoria libre y pasó al repetirlo), integración 343 (+3 omitidas sin Redis), seguridad 38, contrato 37, base de datos 112 (+4 omitidas). `VirGo-Database`: `npm test` 82/82 y `db:export:api:check` sin diferencias; `check_schema.py`: 24 colecciones, 0 diferencias.

Pendiente: revisión del PR, crear `mfaChallenges` en producción y desplegar.
