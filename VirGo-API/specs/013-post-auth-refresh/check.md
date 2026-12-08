# Check — 013 POST /auth/refresh

| Campo | Valor |
|---|---|
| Módulo | `013-post-auth-refresh` |
| Estado del spec | Aprobado por producto/Móvil; implementación verificada localmente |
| Revisó | Contrato móvil spec 058, aprobado por producto |

## 1. Especificación

- [x] Contrato móvil cotejado.
- [x] Preguntas abiertas resueltas: rotación, replay revoke, sliding expiry, global rate limit.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `RefreshTokenTests.RefreshRotatesTokenSlidesExpiryAndReplayRevokesTheSession` | ✅ |
| CA-02 | `RefreshTokenTests` invalida tokens unknown/replayed; logout/delete revoke | ✅ |
| CA-03 | `RefreshTokenTests.RefreshRejectsMissingOrOversizedTokenAsProblemDetails` | ✅ |
| CA-04 | `RefreshTokenTests`, `MongoSessionRefreshReplicaSetTests` | ✅ |
| CA-05 | `RefreshTokenTests` old-token replay removes whole session | ✅ |
| CA-06 | `RefreshTokenTests.LogoutRevokesTheRefreshToken`, `AccountDeletionRevokesTheRefreshToken` | ✅ |
| CA-07 | `RefreshTokenTests` invalid, expired/nonexistent | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: 178 | ✅ |
| Integración | `RefreshTokenTests`: 7; total Integration 331 (+3 Redis omitidas) | ✅ |
| Mongo replica set | `MongoSessionRefreshReplicaSetTests` | ✅ |
| Contrato/OpenAPI | `MobileContractTests.OpenApiPublishesEveryEndpoint` | ✅ |
| Seguridad | Global rate limiter; bearer auth no requerido para refresh | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | 128 aceptado por handler; 129 y ausente -> 400 | ✅ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.
