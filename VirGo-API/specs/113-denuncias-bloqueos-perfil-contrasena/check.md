# Verificación — 113

| Criterio | Evidencia | Estado |
|---|---|---|
| CA-01 | `SafetyTests.AnyRoleCanReportAPersonAndTheSameReportIsNotDuplicated` | ✅ |
| CA-02 | `SafetyTests.ABlockInEitherDirectionStopsTheChat` | ✅ |
| CA-03 | `SafetyTests.ProfileCanBeEditedPartially` | ✅ |
| CA-04 | `SafetyTests.ChangingThePasswordClosesEverySessionAndTheNewOneWorks` | ✅ |
| CA-05 | `SafetyTests.FiveWrongCurrentPasswordsLockTheChange` | ✅ |
| Validaciones | `InvalidReportsAre400`, `InvalidProfileEditsAre400`, `InvalidPasswordChangesAre400`, bloqueos inválidos | ✅ |
| Esquemas | `SchemaTests` (25 colecciones, `blocks` único) y `npm test` de `VirGo-Database` (82/82) | ✅ |
| Suite completa | `dotnet test`: 746 correctas, 0 con error (2026-12-09) | ✅ |
| Aprobación del spec | ccabrera-dev8, en chat (2026-12-09) | ✅ |
| Despliegue | `api-deploy` | Pendiente |
