# Check — 098 Caché distribuida con Redis

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `VenueListIsCachedPerFilter` | ✅ |
| CA-02 | `CacheFailureFallsBackToTheSource`, `CatalogStillWorksWhenRedisIsDown` | ✅ |
| CA-03 | `KeysDoNotExposeClientInput` | ✅ |
| CA-04 | `RedisCacheTests` 3/3 contra Upstash (us-east-1, TLS) en 5 s; PING 68 ms (2026-11-29) | ✅ |
| CA-05 | Costo tras desplegar | ⏳ |
| CA-06 | `EditingAVenueRefreshesEveryFilteredList`, `PublishingAVenueRefreshesEveryFilteredList` | ✅ |
| CA-07 | `AFailedPublishKeepsTheCachedLists` | ✅ |

Suites locales (2026-11-29): Unit 49/49, Integration 88/88 (+3 omitidas sin Redis), Security 38/38, Contract 24/24.

- [x] P-01 respondida: Upstash, elegido por Karasu (2026-11-29).
- [ ] P-02: medir el consumo tras desplegar (T9807).
- [ ] PR revisado por otra persona.
