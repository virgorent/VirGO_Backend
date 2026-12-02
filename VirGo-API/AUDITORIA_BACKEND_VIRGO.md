# Auditoría técnica de VirGo API y trazabilidad móvil

> **Nota de revisión (Karasu, 2026-12-02) — leer antes de usar este documento.**
>
> 1. **Renumeración:** los specs nuevos se movieron de 100–104 a **106–110**, porque 100–105 ya existían
>    (100 notices, 101 amenities, 102 compresión, 103 paginación y 104 moderación en `main`; 105 push en el PR #66).
>    Equivalencias: 100→106 idempotencia de reservas, 101→107 ledger de pagos, 102→108 presupuesto del evento,
>    103→109 partidas de cotización, 104→110 elegibilidad de reseñas.
> 2. **Retirado:** `105-list-pagination-contract`, porque duplica `103-paginacion-listados`, ya implementado en `main`.
>    Lo que falte de paginación se propone como cambio a `103`.
> 3. **Base pendiente de corregir (Rafa):** el corte fue el árbol local con controladores sin commit (16) y en parte la
>    app de `main`. En **`origin/main` hay 7 controladores**, y la app vigente es **`origin/feat/mvp-tres-roles`**
>    (15 interfaces Retrofit, 62 llamadas). Las cifras «92 existentes / 0 nuevos» deben reclasificarse en:
>    *existe en main* · *implementado sin fusionar (#37 / árbol local) → portar* · *nuevo*.
> 4. **Referencias ambiguas sin cambiar:** en la matriz y la propuesta, algunos números 100–105 no coinciden con el
>    spec que nombran (p. ej. «spec nuevo 100 para definir event contract»). Rafa debe corregirlos con la tabla del punto 1.
> 5. **Faltan** los cambios anunciados a los specs existentes 008, 009, 062, 069 y 070 (no venían en la entrega).

**Corte inspeccionado:** árbol local de `VirGo-API` y `VirGO_Movil-pr54`, 2 de diciembre de 2026. **Tipo de evidencia:** inspección estática; los cambios locales sin commit forman parte del árbol observado y no equivalen a despliegue ni a estado de `main`. No se ejecutó código ni se consultó producción.

## 1. Resumen ejecutivo

El backend tiene una base de 16 controladores, 92 operaciones HTTP estáticas declaradas (89 acciones de controller + health, readiness y OpenAPI), capas .NET 10 y una implementación extensa local de auth, catálogo, planificación, marketplace, reputación e interacción. La existencia de una ruta no demuestra que cumpla el flujo funcional móvil: hay operaciones que usan persistencia en memoria en pruebas/desarrollo, endpoints que aceptan pagos simulados sin proveedor, contratos incompletos y discrepancias relevantes entre código, esquemas, handoff y SDD.

La app identifica 59 destinos visuales; la auditoría móvil los califica 4 completos y 55 parciales desde perspectiva visual, no funcional. El PR móvil inspeccionado en el árbol distingue solo cinco interfaces Retrofit reales y 62 llamadas HTTP declaradas en un análisis funcional previo; la mayoría de los otros destinos aún son demostraciones. Por tanto, la brecha debe medirse como capacidad backend necesaria para convertir superficies de producto a flujos reales, no como 59 endpoints.

**Decisión de alcance:** no se crean operaciones separadas para pantallas ni se inventan capacidades sin fundamento. Los 92 endpoints existentes se conservan; se especifican cambios donde el contrato/reglas son insuficientes y capacidades nuevas de backend solo cuando la UI/SDD y el modelo de datos las respaldan. Las decisiones no deducibles quedan explícitamente bloqueadas solo en la operación afectada.

## 2. Arquitectura y tecnología verificada

- .NET 10 / ASP.NET Core Web API, controladores; `Api → Application → Domain`, Infrastructure implementa abstractions de Application. DI nativa.
- Kestrel/AWS Lambda, SAM/API Gateway; JWT bearer, configuración SSM y health/readiness. MongoDB.Driver con catálogo en `VirGo-Database`; repositorios en memoria también presentes.
- OpenAPI nativo de ASP.NET Core: `Microsoft.AspNetCore.OpenApi` y `MapOpenApi`; no se halló Swashbuckle ni NSwag. Documento accesible como `/openapi/v1.json`. No reemplazar ni producir `openapi.yaml` aún: no es el formato contractual publicado y la auditoría detecta contratos en conflicto.
- La constitución prohíbe DDL al iniciar API; `VirGo-Database/src/catalog/` es autoridad para schema/índices y `VirGo-API/db/schema` es exportación generada.
- Según README de Database: 22 colecciones, 38 índices secundarios (12 únicos, 2 parciales, 4 TTL; documentación de handoff registra además índice geoespacial), 82 pruebas unitarias y 29 integración. Validación Mongo strict/error.

## 3. Inventario de operaciones existentes

Autorización agrupada: `[A]` anónimo, `[JWT]` bearer, `[client]`, `[owner]`, `[provider]`, `[owner|provider]`, `[admin]`. El control por propiedad ocurre adicionalmente en handlers/controladores, y varía por operación. Total: **89 acciones estáticas** en los 16 controladores, más 3 endpoints transversales = **92**. El conteo es de métodos HTTP/rutas, no de capacidades cumplidas ni de disponibilidad en producción.

| Controlador (operaciones) | Inventario resumido | Contratos/persistencia principal | Cobertura de prueba localizada |
|---|---|---|---|
| Auth (4) | POST register/login/logout/refresh `[A/A/JWT/A]` | `RegisterRequest`, `LoginRequest`, `RefreshRequest`, `PublicUserResponse`; users/sessions | Auth, JWT, input security |
| Users (5) | GET/PATCH `/users/me`, PATCH password, DELETE me `[JWT]`; GET `/{id}/public` `[A]` | perfil, cambio password; users/sessions | Auth/security |
| Venues (9) | GET catalog/mine/detail/availability; POST create/publish/blocks; PATCH detail; DELETE block | `CreateVenueRequest`, `PatchVenueRequest`, availability/block; venues/venueDates | Vertical slice, pricing, mobile contract |
| Quotes (7) | POST create `[client]`; GET list/detail `[JWT]`; POST response `[owner|provider]`, accept/reject `[client]`, expire `[admin]` | `CreateQuoteRequest`, `QuoteResponseRequest`, `QuoteView`; quotes, venues, providers | Quote response, provider quote, booking slice |
| Bookings (7) | POST create `[client]`; GET list/detail/folio/payments `[JWT]`; POST cancel `[JWT]`, payment `[client]` | `CreateBookingRequest`, `BookingResponse`, `CreatePaymentRequest`; bookings/counters/venueDates | booking/quote, vertical slice |
| Events (16) | CRUD event; CRUD guests/tasks/collaborators; `[client]` | contracts en Application; events/eventGuests/eventTasks/users | Events, collaborator |
| Providers (9) | GET catalog/detail; GET/POST/PATCH me; CRUD gigs | provider/gig contracts; providers/gigs | Provider tests |
| Reviews (6) | GET venue/provider; POST create/reply/PATCH/DELETE | review contracts; reviews/bookings/venues/providers | Sin integración dedicada localizada |
| Stats (3) | GET venue/provider/overview `[JWT]` | inline responses; monthlyStats y agregaciones | Sin test dedicado localizado |
| Favorites (3) | GET/POST/DELETE `[JWT]` | interaction DTO; favorites, target snapshots | InteractionTests |
| Conversations (6) | GET/POST/list/detail/messages/send/read `[JWT]` | interaction DTO; conversations/messages | InteractionTests |
| Notices (3) | GET/read/read-all `[JWT]` | notice DTO; notices/users | InteractionTests |
| PaymentCards (5) | CRUD/default `[JWT]` | payment card DTO; paymentCards | InteractionTests; gateway no verificado |
| Assistant (3) | POST/GET/DELETE messages `[JWT]` | assistant DTO; assistantMessages, proveedor Bedrock opcional | AssistantTests |
| Contact (1) | POST `/contact` `[A]` | `ContactRequest`; contactMessages | ContactHealthTests |
| Diagnostics (2) | GET secure `[JWT]`, failure `[A]` solo Testing | diagnóstico | Base/security tests |

Rutas transversales adicionales ya mapeadas: `GET /health`, `GET /api/v1/health/ready`, `GET /openapi/v1.json`; diagnósticos están incluidos en las 89 acciones de controllers. Las tres rutas suman 92. Diagnósticos no son capacidades de producto. Los contratos de salida en varios controladores son anónimos/in-line y los wrappers suelen ser `{data: [...]}`; no asumir paginación uniforme.

### Inventario exacto de rutas (conteo por controller)

`Auth (4)`: POST `/api/v1/auth/register`, `/login`, `/logout`, `/refresh`.

`Users (5)`: GET `/api/v1/users/me`, PATCH `/api/v1/users/me`, PATCH `/api/v1/users/me/password`, DELETE `/api/v1/users/me`, GET `/api/v1/users/{id}/public`.

`Venues (9)`: GET `/api/v1/venues`, `/mine`, `/{id}`, `/{id}/availability`; POST `/api/v1/venues`, `/{id}/publish`, `/{id}/blocks`; PATCH `/api/v1/venues/{id}`; DELETE `/api/v1/venues/{id}/blocks/{blockId}`.

`Quotes (7)`: POST `/api/v1/quotes`, `/{id}/response`, `/{id}/accept`, `/{id}/reject`, `/{id}/expire`; GET `/api/v1/quotes`, `/{id}`.

`Bookings (7)`: POST `/api/v1/bookings`, `/{id}/cancel`, `/{id}/payments`; GET `/api/v1/bookings`, `/{id}`, `/by-folio/{folio}`, `/{id}/payments`.

`Events (16)`: GET/POST `/api/v1/events`; GET/PATCH `/{id}`; GET/POST `/{id}/guests`; PATCH/DELETE `/{id}/guests/{guestId}`; GET/POST `/{id}/tasks`; PATCH/DELETE `/{id}/tasks/{taskId}`; GET/POST `/{id}/collaborators`; PATCH/DELETE `/{id}/collaborators/{collaboratorUserId}`.

`Providers (9)`: GET `/api/v1/providers`, `/{id}`, `/me`, `/me/gigs`; POST `/api/v1/providers`, `/me/gigs`; PATCH `/api/v1/providers/me`, `/me/gigs/{id}`; DELETE `/api/v1/providers/me/gigs/{id}`.

`Reviews (6)`: GET `/api/v1/providers/{targetId}/reviews`, `/api/v1/venues/{targetId}/reviews`; POST `/api/v1/reviews`, `/api/v1/reviews/{id}/reply`; PATCH/DELETE `/api/v1/reviews/{id}`.

`Stats (3)`: GET `/api/v1/venues/{id}/stats`, `/api/v1/providers/{id}/stats`, `/api/v1/stats/overview`.

`Favorites (3)`: GET/POST `/api/v1/favorites`; DELETE `/api/v1/favorites/{targetType}/{targetId}`.

`Conversations (6)`: GET/POST `/api/v1/conversations`; GET `/api/v1/conversations/{id}`, `/{id}/messages`; POST `/api/v1/conversations/{id}/messages`; PATCH `/api/v1/conversations/{id}/read`.

`Notices (3)`: GET `/api/v1/notices`; PATCH `/api/v1/notices/{id}/read`; POST `/api/v1/notices/read-all`.

`PaymentCards (5)`: GET/POST `/api/v1/payment-cards`; PATCH/DELETE `/api/v1/payment-cards/{id}`; POST `/api/v1/payment-cards/{id}/default`.

`Assistant (3)`: POST/GET/DELETE `/api/v1/assistant/messages`.

`Contact (1)`: POST `/api/v1/contact`.

`Diagnostics (2)`: GET `/api/v1/_diagnostics/secure`, `/api/v1/_diagnostics/failure`.

Total controller actions = 89; plus `GET /health`, `GET /api/v1/health/ready`, `GET /openapi/v1.json` = **92**. This is route-template count; HTTP verbs on same template are counted as separate operations.

## 4. Verificación funcional y persistencia

### Suficiente como capacidad MVP condicionada a su contrato actual

Catálogo público publicado y detalle (solo campos expuestos), favoritos CRUD, perfil actual GET, eventos CRUD base, invitados/tareas CRUD, conversaciones/mensajes/read, notices/read, catálogo/detail provider, provider own profile y gigs, quote lifecycle para respuestas básicas, bookings list/detail/folio/create, health/OpenAPI. “Suficiente” aquí es para el modelo backend documentado; no afirma calidad visual, despliegue ni proveedor externo. Las matrices marcan casos con controles/contratos aún por completar.

### Incompletitudes confirmadas o que deben corregirse antes de integrar móvil

1. **Respuestas de quote:** DB requiere `response.items`, nota, subtotal, tax, total, validUntil y answeredAt; API request solo expone total/deposit/message. Cotización a provider está parcialmente implementada, contradice el comentario “solo salones”. La semántica de cantidades, impuestos y depósito no es consistente.
2. **Idempotencia:** API acepta header hasta 100 chars; BookingHandler admite 128; DB max 100. La clave se busca antes del alta, la repetición con misma clave pero cuerpo distinto devuelve original sin comparar huella. Pagos reciben header pero deduplican por `PaymentId`, no lo persisten como idempotency key y no resuelven atomicidad concurrente.
3. **Reserva/pago/disponibilidad:** create produce `pending_payment` sin bloquear fecha, pero pago simulado puede confirmar y reservar fecha; reservar disponibilidad, escribir pago/reserva y compensar no es una transacción Mongo. Cancelación calcula reembolso fijo al umbral de 30 días, no es política aprobada y su liberación de fecha ocurre antes de guardar cancelación. `POST payments` acepta estado `completed` del cliente: no es prueba de pago real y debe quedar sandbox/manual explícito.
4. **Quote/event integrity:** create quote acepta `eventId` UUID sin verificar que exista/pertenezca al cliente. Booking revisa cliente/venue/fecha si quote existe, pero evento asociado no es verificado. `Accept` no crea booking; create booking con quote sí acepta quote.
5. **Authorization/propiedad:** revisar aislamiento de colaborador y permiso de escritura para eventos; rutas exigen rol `client` aunque DB contempla collaborators. Bookings read incluye dueño de venue; cancel está disponible a cualquier JWT pero repositorio limita clientId, según código. La política necesita una sola regla explícita para pagos y visibilidad de propietario.
6. **Review eligibility:** no hay integración dedicada identificada; DB requiere bookingId para venue pero API elegibilidad y límite por reservación no son demostrados. Unicidad solo por destino/autor; agregado de rating requiere consistencia.
7. **Pagination/filtering:** listados no muestran `page/pageSize` y mayormente cargan todos. Constitución exige paginación máxima 100; impacto en mobile/catalog/messages.
8. **DTO/schema:** `VenuePhotoRequest` admite url/order pero handoff de DB representa photo object; evento DTO/collection difieren; provider DTO versus schema requiere exactitud de formatos y nombres. Dinero expuesto como JSON decimal y no hay política uniforme del Decimal128/decimal string.
9. **Auth/recovery:** mobile actual en esta checkout solo confirma Retrofit login/register/forgot/reset; `ResetPassword` del cliente históricamente no manda email, API handoff omite cambios recientes; verificar política de enumeración, hash, expiración, revocación y proveedor de correo antes de afirmar funcionalidad completa. Verificación obligatoria es decisión abierta.
10. **Payments cards:** colección contiene `gatewayToken`; tarjeta tokenizada requiere pasarela; endpoint no debe almacenar PAN/CVV ni presentar registro de tarjeta como pago procesado.
11. **Reviews, stats, notice, assistant, Contact, security:** faltan tests focalizados de Review/Stats; assistant puede contestar 503 cuando Bedrock está apagado; avisos no equivalen a push; contact anónimo requiere rate limiting/anti-abuse.

### Colecciones referenciadas (22)

`users`, `passwordResets`, `sessions`, `paymentCards`, `venues`, `venueDates`, `providers`, `gigs`, `reviews`, `monthlyStats`, `events`, `eventGuests`, `eventTasks`, `quotes`, `bookings`, `counters`, `favorites`, `conversations`, `messages`, `notices`, `assistantMessages`, `contactMessages`. Relaciones UUID son lógicas, no foreign keys; validación de ownership vive en API.

## 5. Discrepancias entre fuentes

| Tema | Evidencia en conflicto | Resolución para especificación |
|---|---|---|
| Estado/despliegue | Árbol contiene muchos cambios locales y controladores untracked; specs dicen “implementación local”; handoff Database 2026-11-09 describe API futura. | Tomar código del checkout como evidencia local únicamente; no atribuirlo a `main` ni producción. Actualizar estado y evidencia por ejecución de spec. |
| Alcance Android | Auditoría visual de `origin/main` refiere 59 destinos; análisis funcional del PR #54 usa 55 destinos y 62 llamadas; actual PR móvil tiene 5 interfaces Retrofit. | 59 superficies visuales es unidad de trazabilidad; funcionalidad real se determina desde código móvil actual + arquitectura funcional PR#54, distinguiendo la revisión/corte. |
| Backend “no existe” | `VirGo-Database/docs/API-HANDOFF.md` fechado 2026-11-09 dice que no hay API; API-HANDOFF dentro de VirGo-API describe snapshot 4.4. | Documentos tienen distinto tiempo y propósito. Contrastar source actual; no sobreescribir Database handoff. |
| Quotes | API handoff solo venue, aplicación acepta provider; comentario en `QuotesController` dice solo venue; DB acepta target venue/provider. | Mantener ambos destinos según modelo y tests, corregir comment y cerrar contrato line-items antes de considerar completo. |
| Bookings | API handoff says pending booking no reservation and future confirmation; code supports cancellation/payments and reserve upon payment. | Documentar estados reales y reconocer que pago actual no es gateway ni transacción; no asumir confirmación segura hasta spec. |
| Mongo schema | `VirGo-Database` autoritativo; `VirGo-API/db/schema` copia/export. Handoffs usan versiones y algunos nombres/campos distintos. | Esquema catalog actual prevalece sobre export stale solo tras `db:export:api:check`; los documentos no alteran schema. |
| OpenAPI | API nativa OpenAPI, no Swagger UI/Swashbuckle. | Mantener `/openapi/v1.json`; no generar YAML global ni marcar propuestas como implementadas. |
| SDD | Specs 003–097 existen para rutas, no implican implementación ni check cerrado; 098–906 infra/propuestas. | Mantener carpetas/IDs, actualizar specs afectados y añadir capacidad nueva desde ID disponible; specs nuevos Draft/Ready-for-implementation, no “Aprobado”. |
| Móvil y recovery | arquitectura funcional pide email en reset y enumera el contrato mejorado; mobile Retrofit actual y backend checkout necesitan confrontación de DTO real. | Especificación define email + code + password y tarea coordinada de contrato móvil; no romper DTO sin actualización compatible. |

## 6. Pruebas ubicadas y vacíos de evidencia

Pruebas integración: `AuthTests`, `VerticalSliceTests`, `BookingWithQuoteTests`, `VenuePricingTests`, `ProviderTests`, `ProviderQuoteTests`, `EventsTests`, `EventCollaboratorTests`, `InteractionTests`, `AssistantTests`, `ContactHealthTests`, `BaseApiTests`; contrato `MobileContractTests`; seguridad `JwtSecurityTests`, `InputSecurityTests`, `SecurityHeaderTests`; DB `SchemaTests`, `QuoteResponseDocumentTests`; unitarias `LoginHandlerTests`, `ArchitectureTests`, etc. Hay suites orientadas a booking/quote/events/interactions, pero no se localizó prueba focalizada Review ni Stats. El inventario de test no equivale a cobertura de todos los criterios.

## 7. Alcance de especificación generado

Se dejan documentados en `PLAN_SDD_BACKEND_VIRGO.md` los endpoints existentes (92), operaciones a modificar y operaciones nuevas. Especificaciones nuevas se añaden a IDs libres `106+`, sin duplicar 003–097. Los cambios a contratos existentes se registran en secciones “cambio requerido” de sus specs existentes, conservando sus cuatro archivos. Las decisiones externas —pasarela, política de cancelación/reembolso, aprobación/verificación, reprogramación y capacidades IA/medios— no bloquean módulos independientes.

Clasificación primaria de rutas del plan: 35 suficientes para el caso base, 48 con modificaciones requeridas, 0 endpoints nuevos obligatorios y 9 operaciones existentes con decisión pendiente. Los 9 endpoints se enlistan en plan; cada decisión bloquea solo la regla asociada, no los demás criterios de ese spec. Verificación de email queda como capacidad nueva condicional, pues la ruta no está implementada y su obligatoriedad no fue decidida. Se prepararon 5 specs nuevos (106–110; el de paginación se retiró por duplicar `103`); se actualizaron 5 specs existentes (008, 009, 062, 069 y 070). No se cuentan los specs preexistentes como “generados” en esta ejecución.

**No se genera `openapi.yaml`**: OpenAPI nativo ya publica documento; aún existen decisiones que alteran esquemas, el archivo YAML podría contradecir el runtime y una propuesta no se debe anunciar como endpoint desplegado.
