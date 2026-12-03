# Check — 085 POST /conversations

| Campo | Valor |
|---|---|
| Módulo | `085-post-conversations` |
| Estado del spec | En implementación (pedida por Karasu, 2026-12-03) |
| Revisó | — |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | `ConversationsTests.StartingTwiceReturnsTheSameConversation` | ✅ |
| CA-02 | `InputSecurityTests (ruta protegida) y OnlyClientsStartConversationsAndAnonymousGets401` | ✅ |
| CA-03 | `ConversationsTests.StartValidatesByField` | ✅ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | `ConversationsTests`: 11/11 | ✅ |
| Seguridad | Totales: — | ⏳ |
| Mutación | Puntaje: — % | ⏳ |
| Humo | `smoke.sh` | ⏳ |
| Validación de longitudes | Límite, límite + 1 y 1500 caracteres | ⏳ |

## 4. PR y despliegue

- [ ] PR: enlace —
- [ ] Una revisión aprobada.
- [ ] URL y JSON probado entregados a Móvil.

## 5. Memoria

- [ ] Entrada en `memoria.md`.
