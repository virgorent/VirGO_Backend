# Spec — 065 POST /quotes/:id/expire

| Campo | Valor |
|---|---|
| Módulo | `065-post-quotes-id-expire` |
| Endpoint | Retirado; expiración gestionada por `quotes.expire` (spec 905) |
| Versión | 1.0.0 |
| Estado | Retirado: no hay endpoint HTTP de expiración |
| Fecha | 2026-11-05 |
| Grupo | Respuesta de cotizaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.8 |
| Consumido por Móvil | proceso interno |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

El vencimiento es interno y lo realiza el worker `quotes.expire`; no se expone como endpoint HTTP.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | El worker marca `expired` las cotizaciones abiertas cuando pasa la fecha del evento o `response.validUntil`. |
| RF-02 | La validez de una respuesta es de 15 días desde que responde el propietario (C7). |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una cotización expirada, **cuando** ejecuta el worker, **entonces** queda marcada `expired` sin endpoint HTTP. |

## 5. Fuera de alcance

- Otros endpoints del grupo Respuesta de cotizaciones.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | ¿Quién ejecuta el vencimiento? | Resuelta: worker programado `quotes.expire`, spec 905. |
