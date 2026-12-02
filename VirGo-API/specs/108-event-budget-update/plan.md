# Plan 108 — PATCH presupuesto de evento

## Constitution Check
Reutiliza PATCH existente, no endpoint por pantalla, respeta domain ownership y DB catalog, decimals exactos, JSON merge documentado, no schema change. No inventar collaborator permission.

## Diseño y secuencia
1. Inspeccionar `EventsController`, contracts/handler/repository y event schema export.
2. Acordar omitted/null semantics y roles edit finance; default deny colaboradores sin permiso conocido.
3. Añadir comando Application específico de patch financiero si el existente reemplaza evento completo; repository `$set` selectivo.
4. Asegurar Decimal128 serialization y `updatedAt`; tratar concurrencia sin perder updates concurrentes.
5. Añadir unit, integration, security, contract tests; schema check.

Dependencias 010 y GET/PATCH event. Sin cambios de móvil requeridos para request descrito salvo confirmar DTO.
