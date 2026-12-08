# Contratos API VirGo: estado actual y diseño de cierre

> **Correcciones de revisión (Rafa, 2026-12-03).**
>
> 1. Se contrastó con `origin/main` (`9d92fd8`): 13 controladores y 69 rutas con atributo HTTP (más health/readiness/OpenAPI). El conteo histórico de 92 operaciones corresponde al checkout local auditado y no se anuncia como estado de `main`; las rutas se clasifican por grupo en `AUDITORIA_BACKEND_VIRGO.md`.
> 2. App de referencia: `origin/feat/mvp-tres-roles` (PR #54), con 15 archivos de API Retrofit, 16 declaraciones de interfaz y 62 métodos HTTP. Se toma su contrato pendiente como fuente para datos de presupuesto/pagos y se distingue UI de llamadas reales.
> 3. IDs funcionales nuevos: `106` idempotencia, `107` ledger sandbox, `108` presupuesto, `109` partidas de cotización, `110` elegibilidad de reseñas. 105 está reservado por PR #66 para push; la propuesta 105 de paginación se retiró por duplicar `103`.
> 4. Se corrigieron referencias cruzadas y se añadieron los cambios de contrato a 008, 009, 062, 069 y 070.

**Convención de inventario:** `MAIN` = ruta verificada en `origin/main`; `PORTAR` = ruta hallada solo en el snapshot local auditado, requiere integrar y revalidar; `CAMBIO` = mantener ruta y ajustar contrato/reglas; `NUEVA` = necesidad sin ruta ni implementación local; `CONDICIONAL` = no crear hasta resolver decisión. La sección 1 conserva el inventario histórico local de 92 operaciones; no afirma despliegue. JSON `camelCase`, UTF-8, errores `application/problem+json` con `traceId`, fechas calendario `yyyy-MM-dd`, instantes UTC ISO-8601 y dinero JSON decimal MXN. Respetar el schema al serializar Decimal128. JWT bearer salvo indicación.

## 1. Registro de APIs del snapshot auditado (92 rutas; estado actual de main: 72)

| Grupo | Rutas existentes y propósito | Request/response en código o límite | Seguridad y resultado |
|---|---|---|---|
| Auth | POST `/api/v1/auth/register`, `/login`, `/logout`, `/refresh` | Register name/email/password/phone/role? → public user; Login email/password → token/session/user; refresh token → tokens; logout vacío | Anónimo salvo logout JWT; 201/200/204, 400/401/409 |
| Users | GET/PATCH `/api/v1/users/me`, PATCH `/me/password`, DELETE `/me`, GET `/{id}/public` | inline profile (id/name/email/role/phone/city/defaultGuests/isVerified); cambios definidos por DTO | JWT salvo public; 200/204/400/404 |
| Venues | GET `/venues` (`zone`,`category`); `/mine`; `/{id}`; `/{id}/availability` (`from`,`to`); POST `/venues`, `/{id}/publish`, `/{id}/blocks`; PATCH `/{id}`; DELETE `/{id}/blocks/{blockId}` | Create/PatchVenueRequest; date block date/reason/note; output inline / venue / availability | catálogo/detail/availability A; mine owner; create/edit/publish owner; block JWT+owner; 200/201/204/400/404/409 |
| Providers | GET `/providers` (filters), `/{id}`, `/me`, `/me/gigs`; POST `/providers`, `/me/gigs`; PATCH `/me`, `/me/gigs/{id}`; DELETE `/me/gigs/{id}` | Provider/Gig DTO; respuesta ProviderResponse/GigResponse | público catálogo; provider-own endpoints role provider; 200/201/204 |
| Events | GET/POST `/events`; GET/PATCH/DELETE `/{id}`; GET/POST `/{id}/guests`, PATCH/DELETE guest; GET/POST `/{id}/tasks`, PATCH/DELETE task; GET/POST `/{id}/collaborators`, PATCH/DELETE collaborator | contracts en `VirGo.Application.Events`; event has name/type/date/guests/budget/hours + optional venue/design/etc | controller client-only; collaborator permissions not consistently evidenced; 200/201/204/400/404 |
| Quotes | POST `/quotes`; GET `/quotes`, `/{id}`; POST `/{id}/response`, `/accept`, `/reject`, `/expire` | PR #54 `CreateQuoteRequestDto`: target/eventType/eventDate/guests/message? (sin eventId/clientName/target.name); response request total/deposit/message, DB response es line-items | client create/accept/reject, owner/provider response, admin expire; 201/200/400/404/409 |
| Bookings | POST `/bookings`; GET `/bookings`, `/{id}`, `/by-folio/{folio}`, `/{id}/payments`; POST `/{id}/cancel`, `/{id}/payments` | PR #54 `CreateBookingRequestDto`: venueId/date/hours/quoteId?; `Idempotency-Key`; no eventId/deposit. Booking payments no están en `BookingsApi` | create client; reads JWT visibility participant/owner; pago externo de evento por `PATCH /events/{id}` es distinto; 201/200/204/400/404/409 |
| Reputation/stats | GET `/venues/{id}/reviews`, `/providers/{id}/reviews`; POST `/reviews`, `/{id}/reply`; PATCH/DELETE `/reviews/{id}`; GET `/venues/{id}/stats`, `/providers/{id}/stats`, `/stats/overview` | ReviewRequest/Response and inline stats; paging shape not uniform | reads public; write bearer + author/target ownership; stats JWT+resource owner; 200/201/204/400/403/404/409 |
| Interactions | GET/POST `/favorites`; DELETE `/favorites/{targetType}/{targetId}`; GET/POST `/conversations`; GET `/conversations/{id}` and `/messages`; POST message; PATCH `/conversations/{id}/read` | Favorite, Conversation, Message DTOs in InteractionDtos | JWT; records owner or participants; 200/201/204/400/403/404 |
| Notices/cards/assistant | notices GET, PATCH id/read, POST read-all; cards GET/POST/PATCH/DELETE/default; assistant GET/POST/DELETE messages | Notice, PaymentCard, Assistant DTOs | JWT; own-user scope; card token only; assistant may return 503 when inactive |
| Support/ops | POST `/contact`; GET health/readiness/OpenAPI; GET diagnostics secure/failure | ContactRequest; health and diagnostic inline | contact public+rate limit; secure diagnostics JWT; failure Testing only |

## 2. Contratos de modificación obligatoria

### 2.1 Quote response (`POST /api/v1/quotes/{id}/response`)

El contrato del almacenamiento exige line items. La UI de PR #54 solo captura `total`, `deposit?` y `message?`; no puede producir `items` ni `validUntil`. Por tanto, el siguiente request es incompatible tanto con UI como DTO, y solo puede desplegarse tras resolver P-01 de `specs/062-post-quotes-id-response` y coordinar la migración móvil. No sintetizar una partida ni expiración automáticamente. No tratarlo como contrato ya integrado. El total enviado por cliente no es autoritativo:

```json
{"items":[{"concept":"Banquete","qty":150,"unitPrice":850.00}],"note":"Incluye servicio","taxRate":0.16,"deposit":12000.00,"validUntil":"2027-04-15T23:59:59Z"}
```

`items` obligatorio, 1–100 elementos; concept 1–150; qty entero 1–100000; unitPrice >=0 decimal MXN; note requerido (vacío permitido? **PENDIENTE**, preservar mínimo no especificado); `taxRate` 0–1 y `deposit` 0..total serían nuevos campos. `validUntil` futuro y máximo definido por política (**PENDIENTE**). Servidor calcula subtotal = sum(qty×unitPrice), tax y total con redondeo monetario; esquema DB requiere `items,note,subtotal,tax,total,validUntil,answeredAt`. Como DB no guarda taxRate, guardarlo solo como rate requeriría schema change no permitido: la tasa puede derivarse del tax/subtotal o debe acordarse extensión de DB. Esta decisión bloquea congelar ese campo pero no bloquea otros endpoints.

Response `200 QuoteView` con response completa y status answered. Errores: 400 ProblemDetails; 401, 403/404 sin filtrar target, 409 si estado ya no `sent`; 422 no usar salvo convención aceptada.

### 2.2 Crear reserva (`POST /api/v1/bookings`)

```http
Authorization: Bearer <JWT>
Idempotency-Key: <1..100 caracteres>
Content-Type: application/json
```
```json
{"venueId":"uuid","date":"2027-05-15","hours":8,"quoteId":"uuid"}
```

Request móvil cotejado con PR #54: `venueId`, `date`, `hours`, `quoteId?`; `Idempotency-Key` obligatorio; no envía `eventId` ni `deposit`. El servidor calcula anticipo predeterminado de 30 %, resuelve snapshot/total y folio UTC, y crea `pending_payment`. 106 exige same-key/same-payload replay y 409 si el payload difiere. Clave hasta 100, alineada con schema. El POST de pagos no está declarado en `BookingsApi`; los pagos externos del evento usan `PATCH /events/{id}` `externalPayments`. 201 primera creación, 200 replay, 400 validación, 401, 404 no visible, 409 disponibilidad/concurrencia/uso inconsistente de clave.

### 2.3 Pagos/cancelación

`POST /bookings/{id}/payments` actual DTO se considera **registro de pago manual/sandbox**, no cobrar tarjeta. Request existente; no confiar en `status=completed` enviado por mobile para producción. Si sandbox: solo `method=external`/documentar canal y auditar actor; si gateway: callback firmado/idempotente por proveedor definido. Pago confirmado + booking + date reservation requieren atomicidad/recovery idempotente. La política de reembolso actual (50% >=30 días; cero en otro caso) está en código pero no es decisión de negocio demostrada; no publicar como contrato permanente. `POST /cancel` recibe body vacío hoy; response BookingResponse; 200 idempotente al cancelado, 404 no visible, 409 estado/conflicto. Decisión bloquea cálculo exacto de refund, no autorización ni transición.

### 2.4 Listados y errores

Aplicar `page` (>=1) y `pageSize` (1..100; default 20) a listados de producto; devolver `{data:[...],page,pageSize,total}` solo después de verificar compatibilidad Retrofit. Lo anterior es CAMBIO transversal, preservar clientes legacy o versionar si rompe. Error uniforme: `type,title,status,detail,instance,traceId,errors?`; no filtrar stack, existence de datos ajenos, credentials o payment token.

### 2.5 Evento y planeación

El PR #54 usa `EventFinanceRequestDto` con `budgetPlan: Map<String, Double>?` y `externalPayments: List<ExternalPaymentDto>?`; cada pago externo contiene `id`, `concept`, `amount`, `status` y `paidAt?`. `Json { ignoreUnknownKeys = true }` conserva `encodeDefaults=false`; propiedades con default null se omiten. El API trata campo ausente/null como no-op; mapa/lista vacíos sí se serializan y limpian el campo. GET devuelve ambos. `budgetPlan` permite hasta 12 categorías (key hasta 40 caracteres, amount ≥ 0); `externalPayments` es la lista completa, id UUID generado por la app, concept ≤ 150, amount > 0 y status `completed|pending|failed|refunded`. `108` define validación y PATCH parcial sin crear ruta ni colección. No confundir estos apuntes de gasto externo del evento con `POST /bookings/{id}/payments`, que es ledger de una reservación y no aparece en `BookingsApi` de #54. El contrato base de eventos también se verifica contra los DTO de PR #54; no extender el schema desde API.

## 3. Operaciones nuevas o condicionadas

| Operación | Estado | Ruta prevista / decisión |
|---|---|---|
| Extender PATCH event para presupuesto/budgetPlan/externalPayments | CAMBIO de endpoint existente, spec `108` | Mantener `/api/v1/events/{id}` y validar DTO móvil PR #54 con PATCH parcial, sin cambios DB |
| Reprogramar booking | Decisión; no ruta aprobada | Considerar `POST /bookings/{id}/reschedule`; política de quote, fees, conflictos, calendario y permisos no definida |
| Cobro gateway | Condicional, no ruta congelada | Pasarela/webhooks/firma/idempotency y comercio no definidos; no hacer `POST payments` público para certificar cobro |
| Signed upload de medios | Condicional a spec 904 | La infraestructura S3/CloudFront definida en spec, los límites/formats/EXIF aún requieren decisión; solo luego resolver endpoint exacto |
| Recordatorios persistidos/enviados | Decisión | events.reminders ya está en schema; API CRUD se puede especificar como update event si solo persistencia. Scheduling, timezone y delivery requieren producto |
| Invitaciones/compartir | Decisión | collaborators existen; política acceptance/identity/email y permisos requiere definición |
| Recomendaciones | Decisión | algoritmo, personalización, métricas y límites no definidos |
| AI Studio / presupuesto IA | Decisión | Bedrock spec no define el output funcional, modelo, límites ni presupuesto aprobado |

## 4. OpenAPI 3.1

El runtime publica OpenAPI con `Microsoft.AspNetCore.OpenApi`. Los specs SDD describen contrato objetivo y estado; no se agrega YAML global mientras las decisiones críticas de response quote, pagos, refund y patch de eventos siguen abiertas y hay rutas en local no desplegadas. Al ejecutar cada spec, actualizar atributos/metadatos/test de `/openapi/v1.json`, y validar OpenAPI generado contra request/response; Swagger UI no está instalado ni es requisito actual.
