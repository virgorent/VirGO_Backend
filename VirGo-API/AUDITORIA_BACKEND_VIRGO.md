# Auditoría técnica de VirGo API y trazabilidad móvil

> **Correcciones de revisión (Rafa, 2026-12-03).**
>
> 1. Se comparó con `origin/main` (`9d92fd8`): 13 controladores y 69 acciones con atributo HTTP, más 3 endpoints transversales. El total histórico 92 es el checkout auditado, no una afirmación de existencia en `main`.
> 2. Clasificación: rutas verificadas en `main` son existentes; operaciones vistas solo en el checkout auditado se marcan como código local/no fusionado para portar y validar; operaciones que no están en ninguno se mantienen como nuevas o condicionadas. No se cuenta una pantalla demo como endpoint.
> 3. App vigente cotejada: `VirGO_Movil` `origin/feat/mvp-tres-roles` (PR #54), 15 archivos de API Retrofit, 16 interfaces y 62 métodos HTTP. Las 59 superficies visuales se mantienen como unidad de trazabilidad, no como conteo de llamadas.
> 4. Specs funcionales nuevos renumerados 106–110: 100–104 ya están en `main` y 105 está reservado por el PR #66 de push (aún no en `main` al corte). Se retiró la propuesta 105 de paginación por duplicar 103. Referencias y cambios 008/009/062/069/070 corregidos.

**Corte inspeccionado:** árbol local de `VirGo-API` y `VirGO_Movil-pr54`, 2 de diciembre de 2026. **Tipo de evidencia:** inspección estática; los cambios locales sin commit forman parte del árbol observado y no equivalen a despliegue ni a estado de `main`. No se ejecutó código ni se consultó producción.

## 1. Resumen ejecutivo

El checkout auditado contenía 16 controladores y 92 operaciones HTTP (89 acciones de controller + health, readiness y OpenAPI). Ese conteo es un snapshot local. En `origin/main` (`9d92fd8`) se verificaron 13 archivos controladores, 69 acciones HTTP y tres endpoints transversales (72 operaciones); por tanto, el total local no se presenta como API ya fusionada. Una ruta existente tampoco demuestra que cubra el flujo móvil: hay contratos incompletos, pagos simulados sin proveedor y diferencias con el esquema y el SDD.

La app identifica 59 destinos visuales; la auditoría visual los califica 4 completos y 55 parciales, no desde la integración funcional. En la rama `origin/feat/mvp-tres-roles` del PR #54 se encontraron 15 archivos con 16 interfaces Retrofit y 62 métodos HTTP declarados. La brecha se mide como capacidad backend para convertir superficies en flujos reales, no como 59 endpoints.

**Decisión de alcance:** no se crean operaciones separadas para pantallas ni se inventan capacidades sin fundamento. La tabla de rutas distingue lo verificado en `main`, lo observado solo en el checkout auditado (portar/revalidar) y las capacidades nuevas condicionadas por app/modelo de datos. Las decisiones no deducibles quedan explícitamente bloqueadas solo en la operación afectada.

### Estado consolidado informado — 2026-12-03

Este resumen de avance y producción fue proporcionado por el equipo para la auditoría; no se ejecutó una comprobación nueva contra la cuenta AWS, Play Console o cada dispositivo durante esta actualización.

| Parte | Avance reportado | Estado y trabajo pendiente |
|---|---:|---|
| Proyecto | ~85 % | Backend casi completo; el principal trabajo pendiente está en Móvil y su integración/release. |
| API en producción | ~93 % | La app consume 59 endpoints: 55 en producción; faltan tres operaciones de reseñas de salón y contacto. `POST /contact` está en el PR #92, pendiente de revisión. El inventario de producto cuenta 69 endpoints; las rutas de health/readiness/OpenAPI se contabilizan aparte. |
| Base de datos | Lista | 22 colecciones e índices. Los validadores de colecciones nuevas están en modo aviso; cinco colecciones antiguas no tienen validador. Pendiente de Esau. |
| Servicios backend | En producción | IA, mapa, fotos, chat, proveedores y borrado de cuenta probados con una cuenta temporal. |
| App | ~75 % | Pendiente fusionar #54 → #61 → #63 → #64 → #65, resolver #66 (CodeQL), generar APK 0.3.0 e instalarlo. |
| Play | Pendiente | Aviso de privacidad en #67; falta declararlo en Play Console. Chat sin denunciar/bloquear usuarios. |
| Pruebas en dispositivo | ~80 % | Suite en #64; falta fusionarla y probar con una cuenta de producción. |

Los porcentajes de app (~75 % del avance de integración/release y ~70 % de preparación de auditoría de la sección 2) tienen distinto alcance y no deben promediarse.

### Hallazgos de auditoría

**Sección 1 — backend, ~90 % listo.** Hay evidencia reportada de infraestructura AWS con SAM y HTTPS; CI con Gitleaks, CodeQL, Semgrep, SonarCloud, ZAP, Checkov y revisión de dependencias; CD mediante OIDC; specs por endpoint, agentes, skills y memoria; pruebas unitarias, seguridad, integración, contrato, base de datos, rendimiento y mutación; Redis/Upstash y caché; logout; MongoDB e índices; CloudFront; CloudWatch; rate limiting, paginación, compresión y versionado `/api/v1`.

Puntos que se esperan débiles: no hay WAF por costo; no hay balanceador propio (API Gateway cumple esa función); sesiones en MongoDB y no Redis; el sistema no es fintech; `docs/PRUEBAS.md` está desactualizado; algunos endpoints recientes aún no tienen evidencia de los tres tipos de pruebas.

**Sección 2 — app, ~70 % lista para auditoría.** Se espera buen resultado en borrado de cuenta, IA generativa, logout con endpoint, sesión persistente, permisos mínimos y filtro de texto. Puntos débiles: no hay notificaciones push ni Machine Learning; fotos solo validan tipo/tamaño, sin revisión de contenido; chat sin denunciar/bloquear.

**Sección 3 — pruebas en dispositivo, ~80 %.** La suite está en el PR #64. Faltan su fusión y una cuenta de prueba en producción.

## 2. Arquitectura y tecnología verificada

- .NET 10 / ASP.NET Core Web API, controladores; `Api → Application → Domain`, Infrastructure implementa abstractions de Application. DI nativa.
- Kestrel/AWS Lambda, SAM/API Gateway; JWT bearer, configuración SSM y health/readiness. MongoDB.Driver con catálogo en `VirGo-Database`; repositorios en memoria también presentes.
- OpenAPI nativo de ASP.NET Core: `Microsoft.AspNetCore.OpenApi` y `MapOpenApi`; no se halló Swashbuckle ni NSwag. Documento accesible como `/openapi/v1.json`. No reemplazar ni producir `openapi.yaml` aún: no es el formato contractual publicado y la auditoría detecta contratos en conflicto.
- La constitución prohíbe DDL al iniciar API; `VirGo-Database/src/catalog/` es autoridad para schema/índices y `VirGo-API/db/schema` es exportación generada.
- Según README de Database: 22 colecciones, 38 índices secundarios (12 únicos, 2 parciales, 4 TTL; documentación de handoff registra además índice geoespacial), 82 pruebas unitarias y 29 integración. Estado de validadores actualizado por el equipo: los de colecciones nuevas están en modo aviso y cinco colecciones antiguas aún no tienen validador.

## 3. Inventario de operaciones del snapshot local auditado

Autorización agrupada: `[A]` anónimo, `[JWT]` bearer, `[client]`, `[owner]`, `[provider]`, `[owner|provider]`, `[admin]`. El control por propiedad ocurre adicionalmente en handlers/controladores, y varía por operación. Este snapshot local tiene **89 acciones estáticas** en 16 controladores, más 3 endpoints transversales = **92**. El conteo es de métodos HTTP/rutas, no de capacidades cumplidas ni de disponibilidad en `main` o producción.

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

Rutas transversales del snapshot local: `GET /health`, `GET /api/v1/health/ready`, `GET /openapi/v1.json`; diagnósticos están incluidos en las 89 acciones de controllers. Las tres rutas suman 92 en ese snapshot. Diagnósticos no son capacidades de producto. Los contratos de salida en varios controladores son anónimos/in-line y los wrappers suelen ser `{data: [...]}`; no asumir paginación uniforme.

### Inventario exacto del snapshot local (conteo por controller)

**Estado contra `origin/main` (`9d92fd8`):** los 69 atributos HTTP actuales se clasifican como *existentes en main*. El inventario detallado que sigue registra el snapshot local auditado de 16 controladores/89 acciones, no pretende ser el inventario de `main`. Las operaciones del snapshot local que no tienen ruta equivalente en `main` son *implementadas localmente/no fusionadas → portar y revalidar*; no se llaman “nuevas”. En particular: `PATCH /users/me`, `PATCH /users/me/password`; `GET/POST /bookings/{id}/payments`, `POST /bookings/{id}/cancel`; CRUD de `/events/{id}/collaborators`; escritura/lectura de reseñas fuera del `GET /providers/{id}/reviews`; `/stats/*`; `/payment-cards/*`; `POST /contact`; y `DELETE /providers/me/gigs/{id}`. Las nuevas operaciones de `main` no presentes en ese snapshot —verificación/recuperación, uploads y AI ideas— se clasifican como *existentes en main*, no se vuelven a proponer. **Nuevas rutas obligatorias por esta auditoría: 0**; las propuestas 106–110 modifican rutas existentes o detallan reglas. Los cambios funcionales marcados en las filas de la matriz distinguen estos grupos.

| Categoría | Estado | Conteo/criterio |
|---|---|---|
| Existe en `main` | Verificado por inspección de `origin/main` (`9d92fd8`), separado del inventario histórico de abajo | 69 acciones HTTP + 3 transversales (72 operaciones) |
| Implementado en snapshot local, no equivalente en `main` | Candidato a portar; requiere revalidación contra código y esquema actuales | Las rutas señaladas arriba; no sumar como disponibilidad desplegada |
| Nuevo | Solo si la app/modelo necesita una operación sin ruta existente ni implementación local | 0 obligatorias en esta auditoría; gateway, reprogramación e invitaciones permanecen decisiones/condicionales |

`Auth (4, snapshot local)`: POST `/api/v1/auth/register`, `/login`, `/logout`, `/refresh`.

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

Snapshot local: 89 controller actions + `GET /health`, `GET /api/v1/health/ready`, `GET /openapi/v1.json` = **92**. This is route-template count; HTTP verbs on same template are counted as separate operations. Current `main` is separately counted above.

## 4. Verificación funcional y persistencia

### Suficiente como capacidad MVP condicionada a su contrato actual

Catálogo público publicado y detalle (solo campos expuestos), favoritos CRUD, perfil actual GET, eventos CRUD base, invitados/tareas CRUD, conversaciones/mensajes/read, notices/read, catálogo/detail provider, provider own profile y gigs, quote lifecycle para respuestas básicas, bookings list/detail/folio/create, health/OpenAPI. “Suficiente” aquí es para el modelo backend documentado; no afirma calidad visual, despliegue ni proveedor externo. Las matrices marcan casos con controles/contratos aún por completar.

### Incompletitudes confirmadas o que deben corregirse antes de integrar móvil

1. **Respuestas de quote:** UI/DTO de PR #54 solo capturan total/deposit/message; DB y 109 requieren partidas y `validUntil`. Incompatibilidad confirmada; requiere migración de pantalla/DTO o mantener 062 scalar y bloquear 109. No sintetizar partidas ni expiración. Cotización a provider no se infiere de `QuotesApi` móvil actual.
2. **Idempotencia:** API acepta header hasta 100 chars; BookingHandler admite 128; DB max 100. La clave se busca antes del alta, la repetición con misma clave pero cuerpo distinto devuelve original sin comparar huella. Pagos reciben header pero deduplican por `PaymentId`, no lo persisten como idempotency key y no resuelven atomicidad concurrente.
3. **Reserva/pago/disponibilidad:** create produce `pending_payment` sin bloquear fecha, pero pago simulado puede confirmar y reservar fecha; reservar disponibilidad, escribir pago/reserva y compensar no es una transacción Mongo. Cancelación calcula reembolso fijo al umbral de 30 días, no es política aprobada y su liberación de fecha ocurre antes de guardar cancelación. `POST payments` acepta estado `completed` del cliente: no es prueba de pago real y debe quedar sandbox/manual explícito.
4. **Quote/event integrity:** el DTO backend del snapshot permite `eventId`, pero `CreateQuoteRequestDto` de PR #54 no lo envía; `CreateBookingRequestDto` tampoco envía `eventId`. No hacer esos campos obligatorios para compatibilidad móvil. `Accept` no crea booking; create booking con quote sí resuelve la cotización.
5. **Authorization/propiedad:** revisar aislamiento de colaborador y permiso de escritura para eventos; rutas exigen rol `client` aunque DB contempla collaborators. Bookings read incluye dueño de venue; cancel está disponible a cualquier JWT pero repositorio limita clientId, según código. La política necesita una sola regla explícita para pagos y visibilidad de propietario.
6. **Review eligibility:** no hay integración dedicada identificada; DB requiere bookingId para venue pero API elegibilidad y límite por reservación no son demostrados. Unicidad solo por destino/autor; agregado de rating requiere consistencia.
7. **Pagination/filtering:** listados no muestran `page/pageSize` y mayormente cargan todos. Constitución exige paginación máxima 100; impacto en mobile/catalog/messages.
8. **DTO/schema:** `EventFinanceRequestDto` de PR #54 tiene ambos campos con default null; `Json { ignoreUnknownKeys = true }` conserva `encodeDefaults=false`, por lo que los defaults se omiten. El API debe tratar campos ausentes/null como no-op y listas/mapas vacíos como clear; agregar wire test. Montos respetan Decimal128. `VenuePhotoRequest`/provider DTO también requieren cotejo con schema.
9. **Auth/recovery:** `AuthApi` de PR #54 usa forgot con `email`, pero `ResetPasswordRequestDto` solo lleva `code` y `password`; el backend debe coordinar el contrato si requiere email para localizar el reset. Verificar enumeración, hash, expiración, revocación y correo antes de afirmar cierre.
10. **Payments cards:** colección contiene `gatewayToken`; tarjeta tokenizada requiere pasarela; endpoint no debe almacenar PAN/CVV ni presentar registro de tarjeta como pago procesado.
11. **Reviews, stats, notice, assistant, Contact, security:** faltan tests focalizados de Review/Stats; assistant puede contestar 503 cuando Bedrock está apagado; avisos no equivalen a push; contact anónimo requiere rate limiting/anti-abuse.

### Colecciones referenciadas (22)

`users`, `passwordResets`, `sessions`, `paymentCards`, `venues`, `venueDates`, `providers`, `gigs`, `reviews`, `monthlyStats`, `events`, `eventGuests`, `eventTasks`, `quotes`, `bookings`, `counters`, `favorites`, `conversations`, `messages`, `notices`, `assistantMessages`, `contactMessages`. Relaciones UUID son lógicas, no foreign keys; validación de ownership vive en API.

## 5. Discrepancias entre fuentes

| Tema | Evidencia en conflicto | Resolución para especificación |
|---|---|---|
| Estado/despliegue | Árbol contiene muchos cambios locales y controladores untracked; specs dicen “implementación local”; handoff Database 2026-11-09 describe API futura. | Tomar código del checkout como evidencia local únicamente; no atribuirlo a `main` ni producción. Actualizar estado y evidencia por ejecución de spec. |
| Alcance Android | PR #54 contiene 15 archivos Retrofit, 16 interfaces y 62 métodos declarados; el avance operativo posterior reporta 59 endpoints consumidos por la app y 55 activos en producción. | Son cortes/medidas diferentes: las superficies visuales, métodos Retrofit declarados, endpoints invocados y disponibilidad en producción se reportan por separado. |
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

Clasificación del snapshot local: 35 operaciones suficientes para su caso base, 48 con modificaciones y 9 con decisión pendiente; no es un conteo de `main`. Contra `origin/main` (`9d92fd8`) hay 69 rutas de controller y 3 transversales; las rutas locales ausentes en main se identifican como “portar/revalidar” en el inventario, no como nuevas. Esta auditoría no propone nuevas rutas obligatorias. La verificación de email ya existe en main. Se prepararon los specs 106–110 (paginación usa 103) y se actualizaron 008, 009, 062, 069 y 070. El estado consolidado de API/Móvil/Play/pruebas se consigna en la tabla superior como información reportada.

**No se genera `openapi.yaml`**: OpenAPI nativo ya publica documento; aún existen decisiones que alteran esquemas, el archivo YAML podría contradecir el runtime y una propuesta no se debe anunciar como endpoint desplegado.
