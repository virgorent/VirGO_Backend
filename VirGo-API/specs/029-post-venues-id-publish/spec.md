# Spec — 029 POST /venues/:id/publish

| Campo | Valor |
|---|---|
| Módulo | `029-post-venues-id-publish` |
| Endpoint | `POST /api/v1/venues/:id/publish` y `POST /api/v1/venues/:id/unpublish` |
| Versión | 1.0.0 |
| Estado | Aprobado por Móvil/producto; implementación en curso |
| Fecha | 2026-11-05 |
| Grupo | Gestión de salones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.5 |
| Consumido por Móvil | `022-propietario-registrar-salon` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Permitir que el propietario publique y despublique salones propios. Despublicar es reversible (`published → draft`); un salón `deleted` nunca puede restaurarse desde la API.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Gestión de salones: publicar. |
| RF-02 | Solo el rol `owner` y solo sobre sus salones. |
| RF-03 | `POST /unpublish` cambia un salón propio de `published` a `draft`; invalida cachés de catálogo, detalle y propietario. |
| RF-04 | `deleted` no se puede publicar ni despublicar. |
| RF-05 | Publicar fija `publishedAt` (UTC); despublicar conserva ese valor para distinguir un salón pausado (`status=draft` con `publishedAt`) de un borrador nunca publicado. |
| RF-06 | Despublicar no expira ni modifica cotizaciones abiertas; estas permanecen `sent`/`answered`. |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada con permiso, **cuando** llama a `POST /api/v1/venues/:id/publish` con datos válidos, **entonces** recibe 200. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** un recurso de otra persona o inexistente, **cuando** se solicita, **entonces** recibe 403 o 404, sin revelar datos. |
| CA-04 | **Dado** un salón propio publicado, **cuando** se despublica, **entonces** responde 200 con `{ id, status: "draft" }` y desaparece del catálogo/búsqueda. |
| CA-05 | **Dado** un salón `deleted`, **cuando** se intenta publicar o despublicar, **entonces** no se restaura. |
| CA-06 | **Dado** un salón pausado, **cuando** se lista en `/venues/mine`, **entonces** se devuelve `status=draft` y su `publishedAt` anterior. |
| CA-07 | **Dado** cotizaciones abiertas, **cuando** se pausa un salón, **entonces** permanecen abiertas. |

## 5. Fuera de alcance

- Otros endpoints del grupo Gestión de salones.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | Publica directamente el propietario; no requiere administrador en el MVP. | Resuelto |
