# Check — 081 GET /favorites

| Campo | Valor |
|---|---|
| Módulo | `081-get-favorites` |
| Estado del spec | Aprobado por Karasu (2026-12-02) |
| Revisó | Karasu (2026-12-02) |

## 1. Especificación

- [x] Karasu aprobó el spec y contrato (2026-12-02).
- [x] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `FavoritesAndNoticesTests.FavoritesUseMobileShapePaginationAndUniqueIndexConflict` | ✅ |
| CA-02 | `FavoritesAndNoticesTests.FavoritesAndNoticesRequireAuthenticationAndRejectInvalidPages` | ✅ |
| CA-03 | `FavoritesAndNoticesTests.FavoritesUseMobileShapePaginationAndUniqueIndexConflict` (aislamiento por `sub`) | ✅ |
| CA-04 | `FavoritesAndNoticesTests.FavoritesAndNoticesRequireAuthenticationAndRejectInvalidPages` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Repositorio | In-memory cubierto por HTTP; Mongo/Testcontainers pendiente (Docker no disponible) | ⏳ |
| Unitarias | ➖ Reglas verificadas mediante integración | ➖ |
| Integración | 4 pruebas nuevas en `FavoritesAndNoticesTests`; suite completa: 207 aprobadas (+3 omitidas) | ✅ |
| Seguridad | Autenticación, rol y aislamiento cubiertos por integración | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | ➖ Sin cuerpo | ➖ |

## 4. PR y despliegue

- [x] PR: <https://github.com/virgorent/VirGO_Backend/pull/75> (base `develop`).
- [x] CI remoto del PR #75: build, esquema, IaC, análisis y seguridad en verde (2026-12-03).
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [x] Aprobación y decisiones registradas en `memoria.md`.
