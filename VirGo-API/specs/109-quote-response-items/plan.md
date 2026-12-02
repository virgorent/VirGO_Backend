# Plan 109 — Respuesta a quote con partidas

## Constitution Check
Atomic endpoint modification, API layers, DB source of truth, no DDL, monetary decimal, Problem Details, ownership, all test classes. Tax not invented; safe implementation has explicit pending policy gate.

## Secuencia
1. Verify `quotes` schema and QuoteResponseDocument serialization against catalog.
2. Decide temporary `tax=0` behavior; no PR implementation if business requires taxation but no rate approved.
3. Add request DTO/domain calculation that excludes client-supplied totals, bounds line items, sets answeredAt.
4. Persist conditional status update and response shape; enforce venue/provider ownership.
5. Verify docs/test schema + integration and OpenAPI; update old spec 062, handoff notes in API docs.

Tests cover line count, max string/quantity, decimal scale, overflow, boundary and +1, role/owner, duplicate simultaneous responses.
