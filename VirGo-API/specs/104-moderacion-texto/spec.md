# Spec — 104 Moderación de texto

| Campo | Valor |
|---|---|
| Módulo | `104-moderacion-texto` |
| Versión | 0.1.0 |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Fecha | 2026-11-29 |
| Constitución | v1.2.0 ratificada |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Los prompts de evaluación v2 del profesor preguntan: «¿Se valida que no se suba texto inapropiado a la app?». Hoy la API solo valida longitudes: un salón puede publicarse con groserías en su descripción y un cliente puede mandarlas en una cotización que lee el dueño.

Objetivo: rechazar en el servidor el texto con lenguaje ofensivo en todos los campos de texto libre, con un error por campo que la app ya sabe mostrar.

## 2. Alcance

| Endpoint | Campos |
|---|---|
| `POST /api/v1/auth/register` | `name` |
| `POST /api/v1/venues`, `PATCH /api/v1/venues/{id}` | `name`, `shortName`, `description`, `address`, `services[i].name` |
| `POST /api/v1/venues/{id}/blocks` | `note` |
| `POST /api/v1/events`, `PATCH /api/v1/events/{id}` | `name` |
| `POST/PATCH /api/v1/events/{id}/guests…` | `name`, `table` |
| `POST/PATCH /api/v1/events/{id}/tasks…` | `title` |
| `POST /api/v1/quotes` | `message`, `requestedServices` |
| `POST /api/v1/quotes/{id}/response` | `message` |

Fuera de alcance: imágenes (no hay subida todavía), reseñas y chat (no implementados; deben usar este mismo módulo cuando existan), y moderación con IA (Bedrock está apagado por presupuesto).

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Un texto con una palabra de la lista de bloqueo responde `400` con `errors.<campo> = ["Contiene palabras no permitidas."]`. |
| RF-02 | La comparación es **por palabra completa**: «computadora», «disputa», «escultura» o «vergel» no se bloquean. |
| RF-03 | Se normaliza antes de comparar: minúsculas, sin acentos (la «ñ» se conserva), números y símbolos que imitan letras (`4→a`, `3→e`, `1→i`, `0→o`, `5→s`, `7→t`, `@→a`, `$→s`) y letras repetidas (`putaaa`). |
| RF-04 | Se detectan letras separadas por espacios o signos (`p u t a`, `p.u.t.a`) y plurales (`pendejos`). |
| RF-05 | La lista distingue **palabras exactas** y **raíces** (`pendej*` cubre pendejo, pendeja, pendejada). |
| RF-06 | El texto ofensivo **no se guarda** ni se escribe en logs; solo se informa el campo. |

## 4. Requerimientos no funcionales

| ID | Requerimiento |
|---|---|
| RNF-01 | **Mantenimiento:** la lista vive en un archivo (`Moderation/blocklist.txt`) embebido en el ensamblado, para revisarla en un PR sin tocar código. |
| RNF-02 | **Rendimiento:** la lista se carga una vez; revisar un texto de 2 000 caracteres tarda menos de 5 ms (≈0.7 ms medido en local). |
| RNF-03 | **Costo:** $0, sin servicios externos. |

## 5. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** un evento llamado «Fiesta de pendejos», **cuando** se crea, **entonces** responde 400 con `errors.name`. |
| CA-02 | **Dado** «put4», «PÉNDEJO», «putaaaa» o «p u t a», **cuando** se revisa, **entonces** se detecta. |
| CA-03 | **Dado** «Salón para computadoras», «disputa», «escultura» o «Jardín El Vergel», **cuando** se revisa, **entonces** pasa. |
| CA-04 | **Dado** cada endpoint del alcance, **cuando** recibe un texto ofensivo en uno de sus campos, **entonces** responde 400 con ese campo y no guarda nada. |
| CA-05 | **Dado** un texto normal con números («Mesa 15», «XV años»), **cuando** se revisa, **entonces** pasa. |
