# 108 — Actualización del presupuesto de evento

| Campo | Valor |
|---|---|
| Estado | Borrador; contrato cotejado con `VirGO_Movil` PR #54 y pendiente aprobación |
| Operación | Extiende `PATCH /api/v1/events/{id}` existente |
| Dependencias | 000, 010, 043–046 |

## Contrato
JWT role `client`, dueño del evento únicamente (PR #54 §4); colaboradores sin permiso explícito reciben 403/404. Ruta `id` UUID, sin query; JSON `application/json`. El request financiero de Móvil es `EventFinanceRequestDto`: solo `budgetPlan` y `externalPayments`. `NetworkClientFactory` usa `Json { ignoreUnknownKeys = true }`, que conserva `encodeDefaults=false` por defecto. Como ambos campos tienen default `null`, esos valores default se omiten del JSON; el comentario del DTO que indica que nulls no se envían es correcto. Campo ausente/null = sin cambio; mapa/lista vacíos (no nulos) = reemplazar por vacío; valores no nulos = reemplazar campo. Agregar wire test para fijar esta conducta. El campo `budget` general del evento sigue en `EventRequestDto`, fuera del request financiero de este módulo.

```json
{"budgetPlan":{"Salón":60000,"Banquete":45000},"externalPayments":[{"id":"aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa","concept":"Anticipo DJ","amount":3000,"status":"completed","paidAt":"2026-11-20T00:00:00Z"}]}
```

`budgetPlan` es categoría→monto MXN: máximo 12 categorías; cada clave hasta 40 caracteres; monto ≥0. `externalPayments` reemplaza la lista completa; cada elemento trae `id` UUID generado por Móvil, `concept` ≤150, `amount` >0, `status` en `completed|pending|failed|refunded` y `paidAt` opcional en ISO 8601 UTC. El schema `events` no impone máximo de elementos para esta lista; acordar un límite de API antes de aprobar el plan. El estado es un apunte manual de pago externo, no una confirmación de pasarela ni un ledger de `bookings`.

GET/PATCH devuelven el `EventDto` con `budgetPlan` y `externalPayments`; cuando no existen datos, la respuesta contiene mapa/lista vacíos. 200 devuelve solo valores persistidos. 400 ProblemDetails por campos; 401 auth; 403 actor visible sin permiso; 404 evento inexistente/no visible; no inventar 409 de versión cuando schema no define concurrency token.

## Comportamiento
Persistir solo `events.budgetPlan` y `events.externalPayments` existentes, `updatedAt` UTC. No actualizar `events.budget`, balances de booking ni calcular gasto desde pagos. Esquema estricto exige campos documentados y montos Decimal128. No agregar colección, endpoint ni DDL. Autorización client/owner del evento conforme a PR #54; collaborators no obtienen permiso implícito.

## Criterios / pruebas
1. Omitir o enviar null para un campo no modifica ese campo; los valores no nulos actualizan solo su propiedad y preservan otros campos del evento.
2. Rechaza categoría >40, categoría 13, monto negativo/no finito, concept >150, amount ≤0 y status fuera de enum.
3. Actor sin ownership o con rol distinto de client obtiene 403/404 sin filtración.
4. Campos nullable default null se omiten; `budgetPlan:{}` y `externalPayments:[]` se envían y vacían explícitamente esas colecciones.
5. GET devuelve ambos campos vacíos si no existen; response refleja únicamente datos persistidos.
6. Documento satisface schema generado, no crea campos/colecciones.
7. Unit límites/merge; integration ownership/merge/schema; security cross-user; contract OpenAPI contra DTO #54; mutation/smoke.

Pregunta abierta: el schema y PR #54 no especifican máximo de elementos para `externalPayments`; acordar límite de API. La omisión de null defaults se deduce de `encodeDefaults=false`; agregar test de wire para prevenir regresión. Dinero de presupuesto es proyección planificada; `externalPayments` es registro manual, no verificación de pago.
