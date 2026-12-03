# 109 — Respuesta estructurada a cotización

| Campo | Valor |
|---|---|
| Estado | Borrador; decisión fiscal puntual abierta |
| Operación | Modifica `POST /api/v1/quotes/{id}/response` |
| Dependencias | 000, 010, 060–062; opcional 905 para expiry |

## Contrato HTTP
JWT roles owner/provider, y la cuenta debe poseer el target quote. Ruta id UUID, sin query, `application/json`. Sustituir DTO escalar actual por `QuoteResponseRequest` estructurado:

**Compatibilidad Móvil:** PR #54 captura únicamente `total`, `deposit?` y `message?` y no permite editar partidas ni `validUntil`. Este request es incompatible con la UI/API móvil vigente. No desplegar 109 hasta que Producto apruebe y Móvil entregue la migración correspondiente; no transformar el total en una partida sintética ni inventar expiración.

```json
{"items":[{"concept":"Banquete","qty":150,"unitPrice":850.00}],"note":"Servicio incluido","deposit":30000.00,"validUntil":"2027-05-01T23:59:59Z"}
```

`items` requerido 1..100; concept string 1..150; qty int 1..100000; unitPrice decimal >=0; note string max 1000 (empty permitted? validate length; schema permits zero); deposit decimal 0..total; validUntil UTC instant futuro. No se aceptan subtotal/tax/total autoritativos desde caller. El server calcula subtotal con decimal exacto y persiste response `items,note,subtotal,tax,total,validUntil,answeredAt`. Tax: mantener `tax=0` hasta decisión fiscal/aprobación, o integrar tasa configurada si se define; **no inventar tasa de impuesto**. `taxRate` no está en schema y no se agrega.

Response 200 `QuoteView` con response completa/status answered; errors 400 invalid request RFC9457, 401,403/404 no target disclosure, 409 si quote no está `sent` o validUntil inválido; 500 genérico. Response snapshot se mantiene. Ejemplo resumido: `{"id":"...","status":"answered","response":{"items":[{"concept":"Banquete","qty":150,"unitPrice":850.00}],"note":"Servicio incluido","subtotal":127500.00,"tax":0.00,"total":127500.00,"validUntil":"2027-05-01T23:59:59Z","answeredAt":"2027-04-20T18:00:00Z"}}`.

## Reglas y persistencia
Resolve target published/owner association; quote status compare-and-set `sent`; provider puede responder solo target provider propio y owner target venue propio. API actual comment de venue-only se corrige; DB admite venue/provider. `answeredAt` y `updatedAt` clock UTC. Collection quotes schema strict; quote response JSON document must satisfy database schema. Accept only client owner; response idempotence? A repeat identical request after answered returns 409 by current state behavior unless contract explicitly selects replay; no replay decision is needed for response (409).

## Criterios/pruebas
1. Server derives sum qty×unitPrice, no trust client totals; decimal rounding exact.
2. Response conforms all required DB fields and max lengths.
3. Correct target owner/provider can respond; unrelated owner/provider/client denied without data leak.
4. Only sent transitions to answered; races yield one success and one 409.
5. Does not accept `taxRate` or external total fields; tax policy stays explicit zero until decision.
6. Unit arithmetic/validation; integration venue+provider/schema/race; security ownership/roles; contract OpenAPI; mutation/smoke.

**Decisión requerida antes de tax-bearing quote:** equipo contable/product must define tax applicability/rate, rounding and whether total includes tax. This does not block implementing line item/subtotal and explicit zero tax if product approves that temporary behavior; otherwise hold response publication only.
