# Check — 111 Salones cercanos a la ubicación del usuario

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `NearbyVenuesTests.ReturnsVenuesInsideTheRadiusNearestFirst` | ✅ |
| CA-02 | `NearbyVenuesTests.EmptyRadiusIsAnEmptyList` | ✅ |
| CA-03 | `NearbyVenuesTests.InvalidLocationParametersAreFieldErrors` | ✅ |
| CA-04 | `NearbyVenuesTests.ListAndDetailIncludeTheLocation` | ✅ |
| CA-05 | `NearbyVenuesTests.DraftsNeverAppearNearby` | ✅ |
| CA-06 | Humo en producción | ⏳ |

- [x] Spec aprobado por Karasu («sí, apruebo los dos specs», 2026-12-02).
- [ ] PR revisado por otra persona.

Suites locales (2026-12-02): Unit 114/114 (5 nuevas), Integration 214/214 + 3 omitidas sin Redis (11 nuevas), Security 38/38, Contract 24/24, Database 101/101, Performance 3/3. Compilación sin advertencias.

**Límite de la evidencia:** las pruebas usan el repositorio en memoria (Haversine). La consulta `$geoNear` de MongoDB se verifica con el humo en producción (CA-06) tras desplegar.
