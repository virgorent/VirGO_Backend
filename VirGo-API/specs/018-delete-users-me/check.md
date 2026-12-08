# Check — 018 DELETE /users/me

| Campo | Valor |
|---|---|
| Módulo | `018-delete-users-me` |
| Estado del spec | Aprobado v1.1.0 (borrado definitivo) |
| Revisó | Rafael Hernández |

## 1. Especificación

- [x] v1.0.0 aprobada: anonimizar y desactivar.
- [x] v1.1.0: reglas de borrado definitivo aprobadas por Karasu (2026-12-03).
- [x] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 204 y usuario borrado | `AccountDeletionTests.ClientDeletionRemovesPersonalDataAndKeepsAnonymousHistoryForTheOwner` | ✅ |
| CA-02 401 sin token | `InputSecurityTests.ProtectedRoutesRequireAToken` | ✅ |
| CA-03 credenciales anteriores rechazadas | `AuthTests.DeleteAccountRemovesUserAndRevokesAllSessions` | ✅ |
| CA-04 todas las sesiones revocadas | `AuthTests.DeleteAccountRemovesUserAndRevokesAllSessions` | ✅ |
| CA-05 el correo se puede registrar otra vez | `AccountDeletionTests.DeletedEmailCanRegisterAgain` | ✅ |
| CA-06 historial anónimo para el dueño | `AccountDeletionTests.ClientDeletionRemovesPersonalDataAndKeepsAnonymousHistoryForTheOwner` | ✅ |
| CA-07 409 con reservas activas | `ClientWithUpcomingBookingGets409AndKeepsTheAccount`, `OwnerWithUpcomingBookingAtTheirVenueGets409` | ✅ |
| CA-08 salones fuera del catálogo | `AccountDeletionTests.OwnerDeletionRemovesVenuesFromTheCatalogAndExpiresOpenQuotes` | ✅ |
| CA-09 fotos borradas en S3 | `AccountDeletionTests.DeletionRemovesTheOwnersPhotosAndKeepsOthers` (almacenamiento en memoria; S3 real pendiente de despliegue) | ✅ |
| Transacción MongoDB (RF-05) y recálculo de rating tras purga | `MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating` (MongoDB 8.0, rs0 local) | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | No aplica: orquestación cubierta por integración | ➖ |
| Integración | `AuthTests`: 6/6 | ✅ |
| Contrato | `MobileContractTests`: 11/11 | ✅ |
| Seguridad | `InputSecurityTests`: 19/19 | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | ➖ Sin cuerpo | ➖ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md` al cerrar el PR.
