# Check — 082 POST /favorites

| Campo | Valor |
|---|---|
| Módulo | `082-post-favorites` |
| Estado del spec | Aprobado por Karasu (2026-12-02) |
| Revisó | Karasu (2026-12-02) |

## 1. Especificación

- [x] Karasu aprobó el spec y contrato (2026-12-02).
- [x] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `FavoritesAndNoticesTests.FavoritesUseMobileShapePaginationAndUniqueIndexConflict` (venue y provider; copia del servidor) | ✅ |
| CA-02 | `FavoritesAndNoticesTests.FavoritesUseMobileShapePaginationAndUniqueIndexConflict` (rol owner → 403) | ✅ |
| CA-03 | `FavoritesAndNoticesTests.FavoriteRequestRejectsOversizedUntrustedSnapshotFields` (límite, límite + 1, 1500 e inyección) | ✅ |
| CA-04 | `FavoritesAndNoticesTests.FavoritesUseMobileShapePaginationAndUniqueIndexConflict` (duplicado → 409) | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Repositorio | In-memory cubierto por HTTP; Mongo/Testcontainers pendiente (Docker no disponible) | ⏳ |
| Unitarias | ➖ Reglas verificadas mediante integración | ➖ |
| Integración | 4 pruebas nuevas en `FavoritesAndNoticesTests`; suite completa: 207 aprobadas (+3 omitidas) | ✅ |
| Seguridad | Autenticación, rol, inyección y unicidad cubiertos | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | Límite, límite + 1 y 1500 caracteres | ⏳ |

## 4. PR y despliegue

- [x] PR: <https://github.com/virgorent/VirGO_Backend/pull/75> (base `develop`).
- [x] CI remoto del PR #75: build, esquema, IaC, análisis y seguridad en verde (2026-12-03).
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [x] Aprobación y decisiones registradas en `memoria.md`.
