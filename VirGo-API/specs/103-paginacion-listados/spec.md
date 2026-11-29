# Spec — 103 Paginación de listados

| Campo | Valor |
|---|---|
| Módulo | `103-paginacion-listados` |
| Versión | 0.1.0 |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Fecha | 2026-11-29 |
| Constitución | v1.2.0 ratificada |
| Depende de | `098-cache-redis` (PR #61): la llave de caché del catálogo incluye la página |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Los listados devuelven como máximo 100 elementos y no hay forma de pedir los siguientes: si un propietario tiene 120 cotizaciones, las 20 más viejas nunca aparecen. La auditoría con los prompts de evaluación v2 del profesor marcó la paginación como faltante.

Objetivo: paginación por número de página en los listados que pueden crecer, sin cambiar lo que la app recibe hoy cuando no manda parámetros.

## 2. Alcance

| Endpoint | Orden estable |
|---|---|
| `GET /api/v1/venues` | `_id` ascendente |
| `GET /api/v1/quotes` | `createdAt` descendente, luego `_id` |
| `GET /api/v1/bookings` | `createdAt` descendente, luego `_id` |
| `GET /api/v1/events` | `date` ascendente, luego `_id` |

Fuera de alcance: `GET /venues/mine` (se usa también para autorizar y un dueño tiene pocos salones), invitados y pendientes de un evento (siempre pocos y la app los necesita completos).

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Parámetros de consulta `page` (1 a 500, por defecto 1) y `pageSize` (1 a 100, por defecto 100). |
| RF-02 | La respuesta conserva `data` y agrega `page: { number, size, hasMore }`. |
| RF-03 | `hasMore` es `true` solo si existe al menos un elemento después de la página. |
| RF-04 | Sin parámetros, la respuesta trae los mismos elementos que hoy (primeros 100). |
| RF-05 | `page` o `pageSize` fuera de rango responde `400` con el error en el campo (`errors.page`, `errors.pageSize`). Un valor que no es número también responde `400`. |
| RF-06 | La consulta a MongoDB usa `Skip` y `Limit(pageSize + 1)`, con orden estable para que las páginas no repitan ni salten elementos. |

## 4. Requerimientos no funcionales

| ID | Requerimiento |
|---|---|
| RNF-01 | **Seguridad:** el tope de `page` (500) y de `pageSize` (100) limita el `Skip` a 50 000 documentos, para que nadie fuerce recorridos costosos en Atlas M0. |
| RNF-02 | **Compatibilidad:** la app ignora campos desconocidos (`ignoreUnknownKeys = true`), así que `page` en la respuesta no la rompe. |
| RNF-03 | **Caché:** la llave de cada lista del catálogo incluye la página y su tamaño; la versión del catálogo de `098` invalida todas las páginas. |

## 5. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** 3 salones publicados, **cuando** se pide `pageSize=2`, **entonces** llegan 2 y `hasMore = true`; con `page=2`, llega 1 y `hasMore = false`. |
| CA-02 | **Dado** cualquier listado sin parámetros, **cuando** se pide, **entonces** `page` es `{ number: 1, size: 100 }`. |
| CA-03 | **Dado** `page=0`, `page=501`, `pageSize=0` o `pageSize=101`, **cuando** se pide, **entonces** responde `400` con el campo en `errors`. |
| CA-04 | **Dado** un cliente con 3 eventos, **cuando** recorre las páginas de tamaño 2, **entonces** ve cada evento exactamente una vez. |
| CA-05 | **Dado** cotizaciones y reservas, **cuando** se pide `pageSize=1`, **entonces** llega la más reciente y `hasMore` refleja si hay más. |
| CA-06 | **Dado** el catálogo en caché, **cuando** se piden dos páginas distintas, **entonces** cada una tiene su propia entrada y ambas se invalidan al editar un salón. |
