# Spec — 102 Compresión de respuestas

| Campo | Valor |
|---|---|
| Módulo | `102-compresion-respuestas` |
| Versión | 0.1.0 |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Fecha | 2026-11-29 |
| Constitución | v1.2.0 ratificada |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

La auditoría de los prompts de evaluación v2 del profesor pregunta si la API usa *payload compression*. Hoy las respuestas JSON viajan sin comprimir: el catálogo de salones, con descripciones, fotos y categorías, es la respuesta más pesada y la que más se repite.

Objetivo: comprimir las respuestas JSON cuando el cliente lo pide (`Accept-Encoding`), sin abrir un riesgo de seguridad en las respuestas que llevan tokens.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Si la petición trae `Accept-Encoding: br`, la respuesta JSON se comprime con Brotli; si trae `gzip`, con Gzip. Brotli tiene preferencia. |
| RF-02 | Se comprimen `application/json` y `application/problem+json`. |
| RF-03 | Las respuestas comprimidas llevan `Content-Encoding` y `Vary: Accept-Encoding`. |
| RF-04 | Sin `Accept-Encoding`, la respuesta sale igual que hoy. |
| RF-05 | Las rutas de `/api/v1/auth` **nunca** se comprimen. |

## 3. Requerimientos no funcionales

| ID | Requerimiento |
|---|---|
| RNF-01 | **Seguridad (BREACH):** comprimir sobre HTTPS una respuesta que mezcla un secreto con texto del cliente permite deducir el secreto midiendo el tamaño. Las respuestas de `/auth` llevan `accessToken` y `refreshToken`, por eso se excluyen (RF-05). El resto de las respuestas no contiene secretos. |
| RNF-02 | **Rendimiento:** nivel `Fastest` para no gastar CPU de la Lambda. |
| RNF-03 | **Lambda:** el adaptador `Amazon.Lambda.AspNetCoreServer` envía en Base64 las respuestas con `Content-Encoding` `br` o `gzip`, así que API Gateway las entrega íntegras. Se confirma con la prueba de humo después de desplegar. |
| RNF-04 | **Costo:** $0. |

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** `Accept-Encoding: gzip`, **cuando** se pide `GET /api/v1/venues`, **entonces** la respuesta trae `Content-Encoding: gzip` y, al descomprimirla, el mismo JSON. |
| CA-02 | **Dado** `Accept-Encoding: br, gzip`, **cuando** se pide el catálogo, **entonces** se usa `br`. |
| CA-03 | **Dado** ningún `Accept-Encoding`, **cuando** se pide el catálogo, **entonces** no hay `Content-Encoding`. |
| CA-04 | **Dado** `Accept-Encoding: gzip`, **cuando** se hace `POST /api/v1/auth/login`, **entonces** la respuesta no se comprime. |
| CA-05 | **Dado** un error 404 con `Accept-Encoding: gzip`, **cuando** se responde `application/problem+json`, **entonces** también se comprime. |
| CA-06 | **Dado** el despliegue, **cuando** se pide el catálogo por HTTPS con `Accept-Encoding: gzip`, **entonces** llega comprimido y legible. |

## 5. Fuera de alcance

- Compresión en CloudFront para la API (la API no pasa por CloudFront).
- Comprimir peticiones del cliente.
