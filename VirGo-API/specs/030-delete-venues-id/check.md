# Check — 030 DELETE /venues/:id

| Campo | Valor |
|---|---|
| Módulo | `030-delete-venues-id` |
| Estado del spec | Aprobado por producto (2026-12-07); implementación local |
| Revisó | Cesar (reglas de baja y despublicación) |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [x] Preguntas abiertas respondidas por producto.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `VenueLifecycleTests.DeleteRejectsActiveBookingsThenSoftDeletesAndCleansOnlySpecifiedReferences` | ✅ |
| CA-02 | `Authorize(Roles="owner")` en la ruta | ✅ |
| CA-03 | `VenueLifecycleTests.DeleteRejectsActiveBookingsThenSoftDeletesAndCleansOnlySpecifiedReferences` | ✅ |
| CA-04 | `VenueLifecycleTests` verifica que fecha, favoritos y quotes se limpian según regla | ✅ |
| CA-05 | `VenueLifecycleTests` confirma que deleted no aparece en `/venues` ni `/venues/mine` | ✅ |
| CA-06 | Mongo replica set: la reserva histórica queda y la foto sigue en el documento | ✅ |
| CA-07 | Mongo replica set e integración: bloqueos futuros borrados y citas expiradas | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | `VenueLifecycleTests`: 2 casos | ✅ |
| Mongo replica set | `MongoVenueLifecycleReplicaSetTests`: 2 casos contra MongoDB 8 replica set | ✅ |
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
