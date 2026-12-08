# Check — 013 POST /auth/refresh

| Campo | Valor |
|---|---|
| Módulo | `013-post-auth-refresh` |
| Estado del spec | Aprobado por Karasu (2026-12-08) |
| Revisó | — |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `RefreshTests.RefreshReturnsNewTokensWithTheLoginShape` (200, mismo formato que login, el nuevo acceso sirve en `/users/me`) | ✅ |
| CA-02 | `RefreshTests`: token desconocido, ya rotado, sesión vencida y tras logout → 401 Problem Details | ✅ |
| CA-03 | `RefreshTests.MissingTokenIs400` y `VeryLongTokenIs400NotServerError` (1500 caracteres → 400) | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | `VirGo.UnitTests` 178/178 (sin cambios; la lógica se cubre por integración) | ✅ |
| Integración | `RefreshTests` 9/9; suite 335/338 (3 omitidas sin Redis) | ✅ |
| Seguridad | `VirGo.SecurityTests` 38/38; 401 genérico sin pistas y tokens nunca en logs | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | `refreshToken` vacío y de 1500 caracteres → 400 por campo (máx. 512) | ✅ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.
