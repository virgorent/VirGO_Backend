# Check — 065 POST /quotes/:id/expire

| Campo | Valor |
|---|---|
| Módulo | `065-post-quotes-id-expire` |
| Estado del spec | Retirado; proceso interno cubierto por spec 905 |
| Revisó | — |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `QuoteDecisionTests.NoAppRoleCanExpireAQuote` confirma 404; el worker se prueba en `JobTests.QuotesExpireOpenQuotesWithPastEventsOrOlderThanFifteenDays` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | Endpoint HTTP retirado (404); worker probado en suite unitaria | ✅ |
| Seguridad | Sin endpoint HTTP; no hay ruta de administración expuesta | ✅ |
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

Decisión del equipo: retirar `/expire`; las cotizaciones vencen mediante el worker `quotes.expire` de spec 905.
