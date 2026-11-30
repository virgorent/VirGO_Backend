# Check — 102 Compresión de respuestas

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `CompressionTests.CatalogIsGzippedWhenAsked` | ✅ |
| CA-02 | `CompressionTests.BrotliIsPreferred` | ✅ |
| CA-03 | `CompressionTests.NoAcceptEncodingMeansNoCompression` | ✅ |
| CA-04 | `CompressionTests.AuthResponsesAreNeverCompressed` | ✅ |
| CA-05 | `CompressionTests.ProblemDetailsAreCompressed` | ✅ |
| CA-06 | `smoke.sh` tras desplegar | ⏳ |

- [x] Spec aprobado por Karasu («Apruebo 102 y 103», 2026-11-29).
- [ ] PR revisado por otra persona.

Suites locales (2026-11-29): Unit 45/45, Integration 95/95 (7 nuevas), Security 38/38, Contract 24/24, Database 101/101, Performance 3/3. Compilación sin advertencias.
