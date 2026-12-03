# Tareas — 112 POST /auth/email/verify/request

| ID | Tarea | Depende | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T11201 | `ResendVerificationAsync` con enfriamiento de 1 minuto | — | Claude Code | CA-01, CA-02, CA-03 (`EmailVerificationResendTests`) | ✅ |
| T11202 | Ruta `POST /auth/email/verify/request` y DTO | T11201 | Claude Code | CA-04 (`AuthTests.EmailVerifyRequestDoesNotRevealWhetherEmailExists`) | ✅ |
| T11203 | Revisión y fusión | T11202 | Karasu / Rafa | PR | ⏳ |
