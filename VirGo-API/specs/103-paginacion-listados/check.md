# Check — 103 Paginación de listados

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `PaginationTests.CatalogPagesAndReportsHasMore` | ✅ |
| CA-02 | `PaginationTests.ListsWithoutParametersKeepTodaysShape` | ✅ |
| CA-03 | `PaginationTests.OutOfRangeParametersAreFieldErrors`, `NonNumericPageIsRejected` | ✅ |
| CA-04 | `PaginationTests.EventsPagesNeverRepeatOrSkip` | ✅ |
| CA-05 | `PaginationTests.QuotesAndBookingsPageNewestFirst` | ✅ |
| CA-06 | `CacheTests.EachCatalogPageHasItsOwnEntry` | ✅ |

- [x] Spec aprobado por Karasu («Apruebo 102 y 103», 2026-11-29).
- [ ] PR revisado por otra persona.

Suites locales (2026-11-29): Unit 61/61 (12 nuevas), Integration 100/100 + 3 omitidas sin Redis (12 nuevas), Security 38/38, Contract 24/24, Database 101/101, Performance 3/3. Compilación sin advertencias.
