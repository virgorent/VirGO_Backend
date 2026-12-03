# Plan 108 — PATCH presupuesto de evento

## Constitution Check
Reutiliza PATCH existente, no endpoint por pantalla; alinea request/response con `EventFinanceRequestDto`/`EventDto` de PR #54; actualiza solo `budgetPlan` y `externalPayments`; respeta ownership, schema y Decimal128; sin DDL ni permiso implícito a colaboradores.

## Diseño y secuencia
1. Inspeccionar `EventsController`, `EventFinanceRequestDto`, `EventDto`, handler/repository y schema de `events`.
2. `encodeDefaults=false` omite propiedades default null; verificar con test de wire. API trata campo ausente/null como no-op y mapa/lista vacíos limpian explícitamente.
3. Autorizar role client dueño del evento; default deny collaborators sin permiso aprobado.
4. Persistir solo `budgetPlan`, `externalPayments` y `updatedAt`; asegurar serialización Decimal128 y response GET/PATCH.
5. Validar 12 categorías/40 chars/≥0; pago concept 150/amount>0/status enum; determinar límite de lista según schema.
6. Añadir unit, integration, security, contract tests contra DTO PR #54 y schema check.

Dependencias 010 y GET/PATCH event. El request/response se confirma en `origin/feat/mvp-tres-roles` PR #54; no requiere cambio móvil para estos campos.
