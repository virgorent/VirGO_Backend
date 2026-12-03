# Check — 092 POST /notices/read-all

| Campo | Valor |
|---|---|
| Módulo | `092-post-notices-read-all` |
| Estado del spec | Aprobado por Karasu (2026-12-02) |
| Revisó | Karasu (2026-12-02) |

## 1. Especificación

- [x] Karasu aprobó el spec y contrato (2026-12-02).
- [x] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `FavoritesAndNoticesTests.NoticesArePagedOwnerScopedAndUseMobileDtoNames` (solo avisos propios) | ✅ |
| CA-02 | `FavoritesAndNoticesTests.FavoritesAndNoticesRequireAuthenticationAndRejectInvalidPages` | ✅ |
| CA-03 | `FavoritesAndNoticesTests.NoticesArePagedOwnerScopedAndUseMobileDtoNames` (repetición → 0) | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Repositorio | In-memory cubierto por HTTP; Mongo/Testcontainers pendiente (Docker no disponible) | ⏳ |
| Unitarias | ➖ Reglas verificadas mediante integración | ➖ |
| Integración | 4 pruebas nuevas en `FavoritesAndNoticesTests`; suite completa: 207 aprobadas (+3 omitidas) | ✅ |
| Seguridad | Autenticación y actualización de avisos propios cubiertas | ✅ |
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
