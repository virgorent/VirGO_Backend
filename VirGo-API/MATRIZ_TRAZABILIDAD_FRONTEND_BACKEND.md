# Matriz de trazabilidad Android → VirGo API

> **Correcciones de revisión (Rafa, 2026-12-03).**
>
> 1. Se comparó el inventario con `origin/main` (`9d92fd8`): el árbol actual contiene 13 controladores y 69 rutas con atributo HTTP (más health/readiness/OpenAPI). Las cifras históricas de 16 controladores/92 operaciones describen el checkout auditado, no el estado actual de `main`; no se presentan como APIs existentes en `main`.
> 2. La app de referencia es `origin/feat/mvp-tres-roles` de `VirGO_Movil` (PR #54): 15 archivos de API Retrofit, 16 declaraciones de interfaz y 62 métodos HTTP declarados. La interfaz visual no se cuenta como llamada API.
> 3. Specs nuevos 106–110: 100–104 están en `main`; 105 está reservado por PR #66 (push, aún no en `main` al corte). Se retiró la propuesta de paginación 105 por duplicar 103.
> 4. Referencias 100–105 corregidas para apuntar al módulo funcional real; 008, 009, 062, 069 y 070 incluyen ahora los cambios de contrato requeridos.
> 5. Estado operativo informado 2026-12-03: 59 endpoints consumidos por la app, 55 en producción; faltan 3 de reseñas y contacto (#92, pendiente de revisión). Esto es distinto de las 59 superficies visuales de la matriz.

Corte local documentado en `AUDITORIA_BACKEND_VIRGO.md`. Las 59 superficies cuentan destinos visuales, no endpoints. En el estado de ruta, **MAIN** = verificada en `origin/main`; **PORTAR** = presente en el snapshot local auditado pero ausente de `main`; **CAMBIO** = ruta en `main` con contrato/reglas incompletos; **NUEVA** = operación necesaria sin ruta ni implementación local; **DECISIÓN** = comportamiento no inferible. No se califican pantallas demo como llamadas backend.

| # | Superficie Android | Operación backend y estado | Datos/colecciones | Resultado y SDD |
|---:|---|---|---|---|
| 1 | Inicio visitante / preview salón | GET `/venues` suficiente para catálogo; mapas/ubicación real decisión | venues | Lista sin geocálculo; no crear mapas API sin decisión |
| 2 | Login | POST `/auth/login` modificar: contrato/sesión y refresh | users, sessions | Actualizar spec 003 y coordinado 013 |
| 3 | Registro | POST `/auth/register` modificar: límites y rol probado | users | Spec 005, verificar status/validation |
| 4 | Recuperación | POST forgot/reset existentes, modificar | passwordResets, sessions, users | Specs 011–012; email necesario; entrega correo depende 903 |
| 5 | Explorar catálogo | GET `/venues` modificar: page/pageSize y filtros | venues | 007; filtros criterio en código móvil y límites DB |
| 6 | Favoritos | GET/POST/DELETE suficientes en forma base; contrato idempotente/target validation modificar | favorites, venues/providers | 081–083; requerido interacción real |
| 7 | Detalle salón | GET `/venues/{id}` suficiente como lectura pública | venues | 024; campos media/galería depend 904 |
| 8 | IA Studio | No hay capacidad de generación de diseño ni Machine Learning | events, assistantMessages | Decisión de producto/modelo de salida/costo; 906 no define IA Studio |
| 9 | Mi evento | MAIN: GET/POST/PATCH `/events`; PORTAR: CRUD `/events/{id}/collaborators`; DTO detalle/ownership por completar | events | 043–047; `108` para finance |
| 10 | Lista proveedores | GET `/providers` modificar paginación/filtros contrato | providers | 034 |
| 11 | Detalle proveedor | GET `/providers/{id}` suficiente base; media depend 904 | providers, gigs | 035 |
| 12 | Comparar proveedores | Operación no necesaria: datos de catálogo bastan para comparar en cliente | providers | No endpoint redundante |
| 13 | Solicitar cotización | MAIN: POST `/quotes`; validar destino/snapshot; el request móvil no manda `eventId` | quotes, events, venues/providers | 008; contrato de evento `043–047` |
| 14 | Mis cotizaciones | GET `/quotes` modificar page/filter/ownership target | quotes | 060 |
| 15 | Detalle cotización | GET `/quotes/{id}` suficiente con autorización por participante revisada | quotes | 061 |
| 16 | Revisar reservación | MAIN: POST `/bookings`; contrato/idempotencia necesita endurecerse | bookings,counters,venueDates,quotes | 009 y `106`; el ledger está en `107` |
| 17 | Pago/anticipo | PORTAR: GET/POST `/bookings/{id}/payments` no están en `main` ni en `BookingsApi` de #54 | bookings, venueDates, paymentCards | `107` cubre registro manual/sandbox; gateway requiere decisión antes de un spec propio |
| 18 | Comprobante | GET `/bookings/{id}` suficiente como comprobante interno, no fiscal | bookings | 067; no acreditar pago externo |
| 19 | Mis reservaciones | GET `/bookings` modifica paginación/filtros y autorización | bookings,venues | 066 |
| 20 | Administrar reservación | PORTAR: POST cancel no está en `main` ni en `BookingsApi` de #54; reprogramación es decisión | bookings,venueDates | `069`; no fijar política de reembolso hasta aprobación |
| 21 | Presupuesto | CAMBIO en PATCH `/events/{id}` (MAIN): campos financieros nuevos del contrato móvil | events | `108`; `budgetPlan` hasta 12 categorías, montos MXN ≥0 |
| 22 | Presupuesto IA | No existe servicio; depende decisión de IA y gasto | events, Bedrock | Decisión; sin endpoint hasta aprobación 906/modelo |
| 23 | Pagos/saldo evento | CAMBIO en PATCH `/events/{id}` (MAIN): la app registra pagos externos en `events.externalPayments` | events | `108`; no confundir con ledger de reservación (`107`) ni cobro por pasarela |
| 24 | Invitados | CRUD existente, modificar ownership/campos contrato | eventGuests,events | 048–051 |
| 25 | Pendientes/tareas | CRUD existente | eventTasks,events | 052–055; revisar autorización colaborador |
| 26 | Línea de tiempo | Puede derivarse de evento, tareas, quotes y bookings; no requiere persistencia propia | events,eventTasks,quotes,bookings | Definir composición y estados en UI, sin endpoint nuevo inicialmente |
| 27 | Recordatorios | `events.reminders` existe en esquema, no endpoint gestionado | events, SQS/scheduler opcional | Decisión de entrega/horario/timezone; endpoint nuevo condicionado |
| 28 | Compartir evento | Colaboradores existen, faltan mecanismo de invitación/aceptación | events,users | `057–059`; invitación/aceptación sigue siendo decisión de producto |
| 29 | Invitación digital | Event invitation admite template/message, falta render/export/distribución | events | Decisión de formato/canal; no inventar servicio |
| 30 | Recomendados | No hay contrato ni algoritmo aprobado | venues/providers | Decisión de producto, datos y ranking |
| 31 | Opiniones de salón | PORTAR / no producción: GET `/venues/{id}/reviews` ausente en `main` (el GET de provider sí existe) | reviews | 072; test integración por añadir dentro del spec existente |
| 32 | Escribir reseña | PORTAR / no producción: POST `/reviews`; elegibilidad y relación booking incompletas | reviews,bookings | 074 modificar; regla de una reseña/booking |
| 33 | Asistente IA | MAIN: POST `/assistant/messages`; PORTAR: GET/DELETE del snapshot local; Bedrock puede estar apagado | assistantMessages | 093–095, decisión budget/provider 906 |
| 34 | Inicio propietario | GET venues mine + quotes/stats no dashboard atómico | venues,quotes,monthlyStats | Agregación cliente con listados; decisión dashboard si rendimiento exige |
| 35 | Mis salones | GET `/venues/mine` existe | venues | 025; paging y estados |
| 36 | Registrar/editar salón | POST/PATCH `/venues` existen; carga valida tipo/tamaño, no revisa contenido de fotos | venues | 026–029; 904 medios; validar DTO/schema |
| 37 | Calendario/bloqueos | availability, POST/DELETE blocks existentes | venueDates,bookings | 031–033; concurrencia/validation/ownership |
| 38 | Precios/paquetes venue | PATCH venue existe, cálculo pricing no alineado (weekend/season) | venues | `027`; reglas de cálculo requieren definición si dynamic; 105 es push, no pricing |
| 39 | Montajes/planos | setups en venue, archivos dependen media | venues | 027,904 |
| 40 | Solicitudes propietario | GET quotes filtra target; autorización/filters/pagination mejorar | quotes,venues | 060–061 |
| 41 | Detalle/responder solicitud | MAIN: GET + POST response; UI/DTO #54 solo escalares, sin partidas/validUntil | quotes | 062 scalar vigente; 109 incompatible hasta migración móvil/producto |
| 42 | Pagos recibidos owner | Booking read visible para venue owner; list/summary incompleto | bookings,monthlyStats | 066/080; acceso sin exponer datos privados |
| 43 | Estadísticas propietario | PORTAR: GET venue stats/overview no están en `main`; fuente y tests insuficientes | monthlyStats,bookings,quotes | 078/080 modificar; métrica source/period resolvibles; visitas pendiente |
| 44 | Reseñas propietario | PORTAR / no producción: GET + POST reply no están en `main` | reviews,venues | 072/075; ownership y test |
| 45 | Proveedores aliados | Schema `venues.allies`, no CRUD | venues,providers | Decisión producto sobre asociación; no operación inventada |
| 46 | Inicio proveedor | MAIN: profile/quotes/gigs; PORTAR: stats; falta dashboard agregado | providers,quotes,gigs,monthlyStats | 036/060/079; no endpoint por pantalla |
| 47 | Perfil servicio proveedor | GET/POST/PATCH me existen | providers | 036–038 modificar paging/media validation |
| 48 | Galería proveedor | Campos gallery/coverUrl existen, carga medios no | providers | 904; operación de URL presigned condicionada al spec infra |
| 49 | Zonas de cobertura | PATCH provider profile existe | providers | 038; catálogo zonas decision (DB libre) |
| 50 | Solicitudes proveedor | GET quotes visible targets lo admite; verify integration | quotes,providers | 060/061; provider authorization spec 062 |
| 51 | Detalle/crear cotización proveedor | POST response existe, line items no | quotes | 062 modificación; mismo contrato único |
| 52 | Agenda proveedor | gigs CRUD describe agenda, model no overlap rules | gigs,providers | 039–042; reglas de solapamiento decisión |
| 53 | Reseñas proveedor | GET `/providers/{id}/reviews` existe | reviews | 073, añadir tests |
| 54 | Estadísticas proveedor | PORTAR: GET stats no está en `main` | monthlyStats | 079, origen “visits” pendiente |
| 55 | Perfil compartido | GET/PATCH users/me existe | users | 006/015; proteger campos y datos públicos |
| 56 | Mensajes bandeja | GET conversations existe | conversations | 084; pagination unread semantics |
| 57 | Conversación | GET/POST messages, mark-read existen | conversations/messages | 085–089; participantes y concurrencia |
| 58 | Notificaciones | GET/read/read-all existen; son notices in-app, no push | notices/users | 090–092; móvil actual solo declara GET |
| 59 | Ayuda | PORTAR / no producción: POST `/contact`; PR #92 pendiente de revisión | contactMessages | 096; decisión de respuesta/SLA fuera de API |

## Cobertura del destino

- **59/59** superficies mapeadas a operación, composición cliente, decisión o capacidad dependiente; 0 superficies huérfanas.
- **Suficiente base:** catálogo/detail/provider detail/favorites base, evento subresources básicos, quotes list/detail, bookings read, conversación/notices CRUD base, profile GET. No equivale a integración funcional móvil ni a producción.
- **Modificación de existentes:** 39 grupos de capacidad listados arriba con etiquetas `modificar`; un grupo puede tocar más de un endpoint.
- **Nuevas:** no se propone una ruta nueva obligatoria para el MVP demostrable en el árbol salvo endpoints de entrada de pago real/medios/acciones condicionadas a decisión; esas capacidades no deben iniciar antes de resolución. La gestión de finance se extiende al PATCH de evento existente.
- **Pendientes:** IA Studio/presupuesto IA, pagos evento, pago gateway, política cancelación/reprogramación, invitación/compartir, recordatorios delivery, recomendaciones, aliados, visita estadísticas y límites medios.
- **Disponibilidad reportada:** 55 de los 59 endpoints invocados por la app están en producción; las cuatro brechas son las tres operaciones de reseñas de salón y `POST /contact` (PR #92). No equivale a 55 de 59 destinos visuales ni al total de 69 endpoints de producto.

## Diferencia PR#54 vs checkout visual

La auditoría visual usa 59 superficies; el snapshot de PR #54 contiene 62 métodos HTTP declarados; el estado operativo posterior reporta 59 endpoints consumidos y 55 en producción. Son medidas distintas (destinos, métodos declarados, endpoints invocados y disponibilidad). Las pantallas demo no se cuentan como llamadas reales.
