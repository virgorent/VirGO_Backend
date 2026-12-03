# Spec — 090 GET /notices

| Campo | Valor |
|---|---|
| Módulo | `090-get-notices` |
| Endpoint | `GET /api/v1/notices` |
| Versión | 1.0.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-11-05 |
| Grupo | Notificaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.14 |
| Consumido por Móvil | `005-explorar-salones`, `020-comunicacion` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Avisar a cada persona lo que requiere su atención. Este spec cubre solo `GET /api/v1/notices`.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Una persona autenticada con rol `client`, `owner` o `provider` puede consultar solo sus propios avisos. |
| RF-02 | La respuesta contiene `data` con `id`, `type`, `title`, `body`, `readAt` y `createdAt`, compatible con `NoticesResponseDto`; `type` se mapea desde `kind`. |
| RF-03 | Acepta paginación del spec 103 y agrega `page: { number, size, hasMore }` sin cambiar la propiedad `data`. |
| RF-04 | Los avisos se eliminan automáticamente a los 90 días mediante el índice TTL existente. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con rol `client`, `owner` o `provider`, **cuando** llama a `GET /api/v1/notices`, **entonces** recibe 200 con el contrato de `NoticesResponseDto` y metadatos de paginación. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** avisos de varias personas, **cuando** alguien lista los suyos, **entonces** solo recibe avisos cuyo `userId` corresponde al claim `sub`. |
| CA-04 | **Dado** parámetros de página fuera de rango, **cuando** se solicita el listado, **entonces** recibe 400 con error en `page` o `pageSize`. |

## 5. Fuera de alcance

- Otros endpoints del grupo Notificaciones.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | Notificaciones push: fuera de alcance. | Equipo |
