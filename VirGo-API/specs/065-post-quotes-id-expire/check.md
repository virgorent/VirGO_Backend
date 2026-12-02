# Check — 065 POST /quotes/:id/expire

| Campo | Valor |
|---|---|
| Módulo | `065-post-quotes-id-expire` |
| Estado del spec | Borrador |
| Revisó | — |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | ❌ Ningún proceso puede llamarlo: el endpoint exige el rol `admin`, que no existe en `UserRole` (solo `Client`, `Owner`, `Provider`) | ❌ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | `QuoteDecisionTests.NoAppRoleCanExpireAQuote` (cliente, propietario y proveedor → 403; la cotización no cambia) | ✅ |
| Seguridad | `DecisionsRequireAToken(expire)` → 401 | ✅ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | ➖ Sin cuerpo | ➖ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.

## 6. Hallazgo de la prueba (2026-11-29)

El endpoint no se puede usar: `[Authorize(Roles = "admin")]` y ningún usuario tiene ese rol. Las cotizaciones vencen con el worker (`IQuoteExpiry`, tarea programada de `905`), no por HTTP.

**Decisión pendiente del equipo:** quitar el endpoint del spec (lo cubre el worker) o crear un rol/servicio interno que lo llame.
