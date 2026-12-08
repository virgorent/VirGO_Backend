# Check — 029 POST /venues/:id/publish

| Campo | Valor |
|---|---|
| Módulo | `029-post-venues-id-publish` |
| Estado del spec | Aprobado por Móvil/producto; implementación local |
| Revisó | César, equipo Móvil |

## 1. Especificación

- [x] Otra persona revisó el spec.
- [x] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `VenueLifecycleTests` crea y publica el salón | ✅ |
| CA-02 | `VenueLifecycleTests.OnlyOwnerCanUnpublishOrDeleteAndUnpublishRequiresPublishedState` | ✅ |
| CA-03 | `VenueNegativeTests.OwnerCannotPublishAnotherOwnersVenue`, `OwnerGetsNotFoundForUnknownVenue`, `ClientCannotPatchOrPublishAVenue` | ✅ |
| CA-04 | `VenueLifecycleTests` despublica y verifica status draft | ✅ |
| CA-05 | `MongoVenueLifecycleReplicaSetTests.UnpublishOnlyMovesPublishedToDraftAndCannotRestoreDeletedVenue` | ✅ |
| CA-06 | `VenueLifecycleTests` verifica status draft y `publishedAt` preservado; `MongoVenueLifecycleReplicaSetTests` cubre venues existentes sin `publishedAt` | ✅ |
| CA-07 | `VenueLifecycleTests.DeleteRejectsActiveBookingsThenSoftDeletesAndCleansOnlySpecifiedReferences` verifica quote sigue `sent` tras pausa | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | `VenueLifecycleTests`: publicación, despublicación y ciclo de baja | ✅ |
| Mongo replica set | `MongoVenueLifecycleReplicaSetTests.UnpublishOnlyMovesPublishedToDraftAndCannotRestoreDeletedVenue` | ✅ |
| Seguridad | Totales: — | ⏳ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | ➖ Sin cuerpo | ➖ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.
