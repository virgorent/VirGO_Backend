# Check — 087 GET /conversations/:id/messages

| Campo | Valor |
|---|---|
| Módulo | `087-get-conversations-id-messages` |
| Estado del spec | En implementación (pedida por Karasu, 2026-12-03) |
| Revisó | — |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `ConversationsTests.ClientAndOwnerExchangeMessages` | ✅ |
| CA-02 | `Autorización global [Authorize]` | ✅ |
| CA-03 | `ConversationsTests.OutsidersGet404` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | `ConversationsTests`: 11/11 | ✅ |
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
