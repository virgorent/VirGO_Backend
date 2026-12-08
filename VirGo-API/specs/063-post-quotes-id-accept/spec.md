# Spec — 063 POST /quotes/:id/accept

| Campo | Valor |
|---|---|
| Módulo | `063-post-quotes-id-accept` |
| Endpoint | `POST /api/v1/quotes/:id/accept` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Fecha | 2026-11-05 |
| Grupo | Respuesta de cotizaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.8 |
| Consumido por Móvil | `008-cotizaciones-cliente` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Responder una cotización y decidir sobre ella. Este spec cubre solo `POST /api/v1/quotes/:id/accept`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Respuesta de cotizaciones: aceptar como cliente. |
| RF-02 | Solo el destino responde y solo el cliente acepta o rechaza. |
| RF-03 | Un estado incompatible responde 409. |
| RF-04 | La aceptación requiere `Idempotency-Key` de 1 a 128 caracteres. La misma clave para la misma cotización devuelve el resultado aceptado; otra clave después de aceptar responde 409. |
| RF-05 | Una cotización respondida se puede aceptar hasta `response.validUntil`, 15 días después de que el propietario responde. Después, el worker la marca `expired`; también la vence si pasa la fecha del evento. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona cliente autenticada con cotización `answered` y `Idempotency-Key` válido, **cuando** llama a `POST /api/v1/quotes/:id/accept`, **entonces** recibe 200. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** una clave repetida para la misma aceptación, **cuando** se reintenta, **entonces** devuelve 200 sin transición adicional; una clave distinta responde 409. |
| CA-05 | **Dado** una cotización cuya respuesta cumplió `response.validUntil`, **cuando** se intenta aceptar, **entonces** responde 409; el worker la expira. |
| CA-06 | **Dado** que falta `Idempotency-Key` o excede 128 caracteres, **cuando** se intenta aceptar, **entonces** responde 400 y no modifica la cotización. |

## 5. Fuera de alcance

- Otros endpoints del grupo Respuesta de cotizaciones.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| — | Sin preguntas abiertas | — |
