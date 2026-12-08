# Spec — 062 POST /quotes/:id/response

| Campo | Valor |
|---|---|
| Módulo | `062-post-quotes-id-response` |
| Endpoint | `POST /api/v1/quotes/:id/response` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Fecha | 2026-11-05 |
| Grupo | Respuesta de cotizaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.8 |
| Consumido por Móvil | `024-propietario-solicitudes`, `028-proveedor-solicitudes` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Responder una cotización y decidir sobre ella. Este spec cubre solo `POST /api/v1/quotes/:id/response`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Respuesta de cotizaciones: responder como salón o proveedor. |
| RF-02 | Solo el destino responde y solo el cliente acepta o rechaza. |
| RF-03 | Un estado incompatible responde 409. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `POST /api/v1/quotes/:id/response` con datos válidos, **entonces** recibe 200. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** un dato inválido o un texto de 1500 caracteres, **cuando** se envía, **entonces** recibe 400 en Problem Details, nunca 500. |
| CA-05 | **Dado** la app del PR #54, **cuando** llama al contrato de respuesta actualmente publicado, **entonces** el request se mantiene compatible (`total`, `deposit` opcional, `message` opcional) hasta que una migración coordinada a partidas sea aprobada. |

## 5. Fuera de alcance

- Otros endpoints del grupo Respuesta de cotizaciones.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | **Incompatibilidad confirmada:** la pantalla y `QuoteAnswerRequestDto` de PR #54 solo capturan `total`, `deposit?` y `message?`; 109 requiere `items` y `validUntil`. ¿Se aprueba migrar UI/DTO móvil a partidas y definir `validUntil`, o se mantiene el contrato scalar y 109 queda bloqueado? No sintetizar una partida única ni inventar expiración sin aprobación. | API + Móvil + Producto |
