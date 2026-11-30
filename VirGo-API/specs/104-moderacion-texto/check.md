# Check — 104 Moderación de texto

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `ModerationTests.OffensiveEventNameIsRejected` | ✅ |
| CA-02 | `TextModerationTests.DetectsEvasions` | ✅ |
| CA-03 | `TextModerationTests.InnocentWordsPass` | ✅ |
| CA-04 | `ModerationTests`: registro, salón (5 campos, crear y editar), nota de bloqueo, evento, invitado (nombre y mesa), pendiente, cotización (mensaje y servicios) y respuesta del dueño; ninguno guarda nada | ✅ |
| CA-05 | `TextModerationTests.NormalTextWithNumbersPasses` | ✅ |

- [x] Spec aprobado por Karasu («Apruebo 104», 2026-11-29).
- [ ] PR revisado por otra persona.

Suites locales (2026-11-29): Unit 109/109 (48 nuevas), Integration 123/123 + 3 omitidas sin Redis (16 nuevas), Security 38/38, Contract 24/24, Database 101/101, Performance 3/3. Compilación sin advertencias.
