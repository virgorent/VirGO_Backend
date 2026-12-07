# Check — 074 POST /reviews

| Campo | Valor |
|---|---|
| Módulo | `074-post-reviews` |
| Estado del spec | Borrador |
| Revisó | — |

## 1. Especificación

- [ ] Otra persona revisó el spec.
- [ ] Preguntas abiertas respondidas.

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 | Prueba | ⏳ |
| CA-02 | Prueba | ⏳ |
| CA-03 | Prueba | ⏳ |
| CA-04 | Booking missing/mismatch/future/cancelled -> error sin mutación | ⏳ |
| CA-05 | Duplicate por author/venue -> 409 | ⏳ |
| CA-06 | Rating aggregate actualizado con la review | ⏳ |
| CA-07 | Duplicate concurrente no incrementa rating dos veces | ⏳ |
| CA-08 | Respuesta 201 DTO compatible con Móvil | ⏳ |

## 3. Pruebas

| Tipo | Evidencia | Estado |
|---|---|---|
| Unitarias | Totales: — | ⏳ |
| Integración | Totales: — | ⏳ |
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
