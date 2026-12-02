# 108 — Actualización del presupuesto de evento

| Campo | Valor |
|---|---|
| Estado | Borrador; contrato apoyado por events schema |
| Operación | Extiende `PATCH /api/v1/events/{id}` existente |
| Dependencias | 000, 010, 043–046 |

## Contrato
JWT; permiso de propietario del evento o collaborator explícitamente autorizado para editar finanzas. Ruta `id` UUID, sin query; JSON `application/json`. Reutiliza `CreateEventRequest` actual solo si el DTO permite patch parcial con distinción omitted/null; resolverlo en implementación. Campos de presupuesto en Mongo `events`: `budget` decimal requerido, `budgetPlan` optional mapa de categoría→Decimal128. Propuesta patch JSON Merge semantics: propiedad omitida = sin cambio; `budget` decimal >=0; `budgetPlan` object de máximo 100 categorías (max longitud key 80), valores decimales >=0; null elimina `budgetPlan` únicamente si la regla de borrar presupuesto se confirma; por defecto null inválido.

```json
{"budget":125000.00,"budgetPlan":{"venue":45000.00,"catering":35000.00}}
```

Response 200 recurso `EventResponse` actualizado (contrato existente a reutilizar; nunca reflejar cambios no persistidos). 400 ProblemDetails por campos; 401 auth; 403 usuario visible sin permiso; 404 evento no visible; 409 conflicto de versión concurrente si API tiene concurrency token (schema no tiene version; usar update condicional y documentar retorno). Ejemplo success: `{"id":"...","budget":125000.00,"budgetPlan":{"venue":45000.00}}` (fragmento del event response).

## Comportamiento
Persistir solo campos existentes `events.budget` y `events.budgetPlan`, `updatedAt` UTC. No actualizar balances/payment ledger ni calcular gasto desde pagos. MongoDB schema strict exige los demás campos documentados y dinero Decimal128. No agregar colección, endpoint ni DDL. Visibilidad y authorization deben resolver acceso event-level; el controller actual role client no basta para collaborator con permiso. Si los collaborators actuales carecen de permiso de finanzas, default deny; diseño de nuevos roles queda pendiente, no autorizar automáticamente.

## Criterios / pruebas
1. Update propio parchea solo budget fields y preserva event fields no enviados.
2. Valida negativo, NaN/infinity, excesiva escala decimal y más de 100 categorías.
3. Actor no-owner/no finanzas obtiene 403/404 sin filtración; otro usuario 404.
4. Dos patches concurrentes no borran campos no enviados; `updatedAt` actualizado.
5. Documento satisface schema generado, no crea campos/colecciones.
6. Unit decimal/patch merge; integration ownership/merge/schema; security collaborators; contract; mutation/smoke.

Decisión: collaborators permisos actuales deben ser comprobados; no se amplía permisos sin regla. Dinero en presupuestos es una proyección planificada, no un pago.
