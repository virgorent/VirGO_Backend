# Tareas — 113 Verificación en dos pasos por correo (MFA)

| ID | Tarea | Depende | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T11301 | `User.MfaEnabled`, `SetMfaEnabledAsync` y esquema `users` | — | Claude Code | `SchemaTests`, catálogo | ✅ |
| T11302 | `MfaHandler`, `SessionIssuer` y repositorios de `mfaChallenges` | T11301 | Claude Code | `MfaHandlerTests` | ✅ |
| T11303 | `login` con reto, `mfa/verify`, `mfa/resend` | T11302 | Claude Code | `MfaTests` | ✅ |
| T11304 | `users/me/mfa/enable|confirm|disable` y `mfaEnabled` en `me` | T11302 | Claude Code | `MfaTests` | ✅ |
| T11305 | Plantilla de correo `mfa-code` | — | Claude Code | `MfaHandlerTests.MfaEmailUsesTheAgreedText` | ✅ |
| T11306 | Colección `mfaChallenges` en `db/schema` y `VirGo-Database` | T11301 | Claude Code | `check_schema.py`, `npm test`, `db:export:api:check` | ✅ |
| T11307 | Revisión y fusión | T11306 | Rafa / Cesar / Esaú | PR | ⏳ |
| T11308 | Crear `mfaChallenges` y actualizar el validador de `users` en producción; desplegar | T11307 | Esaú / Karasu | `apply_schema.py --apply`, `API Deploy` | ⏳ |
