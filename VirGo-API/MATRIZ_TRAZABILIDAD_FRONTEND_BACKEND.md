# Matriz de trazabilidad Android → VirGo API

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

Corte local documentado en `AUDITORIA_BACKEND_VIRGO.md`. Las 59 superficies cuentan visual destinations, no endpoints. **Suficiente** se refiere a la operación existente para el caso base; **Modificar** indica que existe ruta, pero contrato, reglas, tests o cobertura no bastan para flujo real; **Nueva** significa que falta una operación necesaria y respaldada; **Decisión** identifica comportamiento que no se infiere de evidencia. No se califican pantallas demo como llamadas backend.

| # | Superficie Android | Operación backend y estado | Datos/colecciones | Resultado y SDD |
|---:|---|---|---|---|
| 1 | Inicio visitante / preview salón | GET `/venues` suficiente para catálogo; mapas/ubicación real decisión | venues | Lista sin geocálculo; no crear mapas API sin decisión |
| 2 | Login | POST `/auth/login` modificar: contrato/sesión y refresh | users, sessions | Actualizar spec 003 y coordinado 013 |
| 3 | Registro | POST `/auth/register` modificar: límites y rol probado | users | Spec 005, verificar status/validation |
| 4 | Recuperación | POST forgot/reset existentes, modificar | passwordResets, sessions, users | Specs 011–012; email necesario; entrega correo depende 903 |
| 5 | Explorar catálogo | GET `/venues` modificar: page/pageSize y filtros | venues | 007; filtros criterio en código móvil y límites DB |
| 6 | Favoritos | GET/POST/DELETE suficientes en forma base; contrato idempotente/target validation modificar | favorites, venues/providers | 081–083; requerido interacción real |
| 7 | Detalle salón | GET `/venues/{id}` suficiente como lectura pública | venues | 024; campos media/galería depend 904 |
| 8 | IA Studio | No hay capacidad de generación de diseño | events, assistantMessages | Decisión de producto/modelo de salida/costo; 906 no define IA Studio |
| 9 | Mi evento | GET/POST/PATCH `/events` modificar: DTO de detalle y ownership | events | 043–047; spec nuevo 100 para definir event contract consolidado |
| 10 | Lista proveedores | GET `/providers` modificar paginación/filtros contrato | providers | 034 |
| 11 | Detalle proveedor | GET `/providers/{id}` suficiente base; media depend 904 | providers, gigs | 035 |
| 12 | Comparar proveedores | Operación no necesaria: datos de catálogo bastan para comparar en cliente | providers | No endpoint redundante |
| 13 | Solicitar cotización | POST `/quotes` modificar validar relación a evento/target | quotes, events, venues/providers | 008; 100 contrato evento prerequisito |
| 14 | Mis cotizaciones | GET `/quotes` modificar page/filter/ownership target | quotes | 060 |
| 15 | Detalle cotización | GET `/quotes/{id}` suficiente con autorización por participante revisada | quotes | 061 |
| 16 | Revisar reservación | POST `/bookings` modificar validación quote/precio/availability/idempotencia | bookings,counters,venueDates,quotes | 009; 101 pagos y confirmación manual sandbox |
| 17 | Pago/anticipo | POST `/bookings/{id}/payments` incompleto para pago externo | bookings, venueDates, paymentCards | 101 listo para ledger manual; gateway queda decisión 102 |
| 18 | Comprobante | GET `/bookings/{id}` suficiente como comprobante interno, no fiscal | bookings | 067; no acreditar pago externo |
| 19 | Mis reservaciones | GET `/bookings` modifica paginación/filtros y autorización | bookings,venues | 066 |
| 20 | Administrar reservación | POST cancel existe pero política no aprobada; reprogramar decisión | bookings,venueDates | 069 cambio; 102 decisión reprogramación/policy |
| 21 | Presupuesto | Campos `events.budget/budgetPlan` existen, API patch incompleta | events | 103 extensión finance patch, validaciones decimales |
| 22 | Presupuesto IA | No existe servicio; depende decisión de IA y gasto | events, Bedrock | Decisión; sin endpoint hasta aprobación 906/modelo |
| 23 | Pagos/saldo evento | No existe ledger de pagos de evento distinto de booking | events | Decisión de alcance/entidad; no confundir pagos registrados de reserva |
| 24 | Invitados | CRUD existente, modificar ownership/campos contrato | eventGuests,events | 048–051 |
| 25 | Pendientes/tareas | CRUD existente | eventTasks,events | 052–055; revisar autorización colaborador |
| 26 | Línea de tiempo | Puede derivarse de evento, tareas, quotes y bookings; no requiere persistencia propia | events,eventTasks,quotes,bookings | Definir composición y estados en UI, sin endpoint nuevo inicialmente |
| 27 | Recordatorios | `events.reminders` existe en esquema, no endpoint gestionado | events, SQS/scheduler opcional | Decisión de entrega/horario/timezone; endpoint nuevo condicionado |
| 28 | Compartir evento | Colaboradores existen, faltan mecanismo de invitación/aceptación | events,users | 104 decisión de invitación, canal y onboarding |
| 29 | Invitación digital | Event invitation admite template/message, falta render/export/distribución | events | Decisión de formato/canal; no inventar servicio |
| 30 | Recomendados | No hay contrato ni algoritmo aprobado | venues/providers | Decisión de producto, datos y ranking |
| 31 | Opiniones de salón | GET `/venues/{id}/reviews` existe | reviews | 072; test integración por añadir dentro del spec existente |
| 32 | Escribir reseña | POST `/reviews` existe; elegibilidad y relación booking incompletas | reviews,bookings | 074 modificar; regla de una reseña/booking |
| 33 | Asistente IA | POST/GET/DELETE existentes; Bedrock puede estar apagado | assistantMessages | 093–095, decisión budget/provider 906 |
| 34 | Inicio propietario | GET venues mine + quotes/stats no dashboard atómico | venues,quotes,monthlyStats | Agregación cliente con listados; decisión dashboard si rendimiento exige |
| 35 | Mis salones | GET `/venues/mine` existe | venues | 025; paging y estados |
| 36 | Registrar/editar salón | POST/PATCH `/venues` existen, media/upload y publish stages parciales | venues | 026–029; 904 medios; validar DTO/schema |
| 37 | Calendario/bloqueos | availability, POST/DELETE blocks existentes | venueDates,bookings | 031–033; concurrencia/validation/ownership |
| 38 | Precios/paquetes venue | PATCH venue existe, cálculo pricing no alineado (weekend/season) | venues | 027 + 105 pricing; reglas de cálculo requieren definición si dynamic |
| 39 | Montajes/planos | setups en venue, archivos dependen media | venues | 027,904 |
| 40 | Solicitudes propietario | GET quotes filtra target; autorización/filters/pagination mejorar | quotes,venues | 060–061 |
| 41 | Detalle/responder solicitud | GET + POST response existen, response items ausentes | quotes | 062 modificar con line items pendientes de impuestos/validUntil |
| 42 | Pagos recibidos owner | Booking read visible para venue owner; list/summary incompleto | bookings,monthlyStats | 066/080; acceso sin exponer datos privados |
| 43 | Estadísticas propietario | GET venue stats/overview existe, fuente y tests insuficientes | monthlyStats,bookings,quotes | 078/080 modificar; métrica source/period resolvibles; visitas pendiente |
| 44 | Reseñas propietario | GET + POST reply existen | reviews,venues | 072/075; ownership y test |
| 45 | Proveedores aliados | Schema `venues.allies`, no CRUD | venues,providers | Decisión producto sobre asociación; no operación inventada |
| 46 | Inicio proveedor | GET profile/quotes/gigs/stats, falta dashboard agregado | providers,quotes,gigs,monthlyStats | 036/060/079; no endpoint por pantalla |
| 47 | Perfil servicio proveedor | GET/POST/PATCH me existen | providers | 036–038 modificar paging/media validation |
| 48 | Galería proveedor | Campos gallery/coverUrl existen, carga medios no | providers | 904; operación de URL presigned condicionada al spec infra |
| 49 | Zonas de cobertura | PATCH provider profile existe | providers | 038; catálogo zonas decision (DB libre) |
| 50 | Solicitudes proveedor | GET quotes visible targets lo admite; verify integration | quotes,providers | 060/061; provider authorization spec 062 |
| 51 | Detalle/crear cotización proveedor | POST response existe, line items no | quotes | 062 modificación; mismo contrato único |
| 52 | Agenda proveedor | gigs CRUD describe agenda, model no overlap rules | gigs,providers | 039–042; reglas de solapamiento decisión |
| 53 | Reseñas proveedor | GET `/providers/{id}/reviews` existe | reviews | 073, añadir tests |
| 54 | Estadísticas proveedor | GET stats existe | monthlyStats | 079, origen “visits” pendiente |
| 55 | Perfil compartido | GET/PATCH users/me existe | users | 006/015; proteger campos y datos públicos |
| 56 | Mensajes bandeja | GET conversations existe | conversations | 084; pagination unread semantics |
| 57 | Conversación | GET/POST messages, mark-read existen | conversations/messages | 085–089; participantes y concurrencia |
| 58 | Notificaciones | GET/read/read-all existen; son notices in-app, no push | notices/users | 090–092; móvil actual solo declara GET |
| 59 | Ayuda | POST contact existe, form backend incompleto anti-abuse | contactMessages | 096; decisión de respuesta/SLA fuera de API |

## Cobertura del destino

- **59/59** superficies mapeadas a operación, composición cliente, decisión o capacidad dependiente; 0 superficies huérfanas.
- **Suficiente base:** catálogo/detail/provider detail/favorites base, evento subresources básicos, quotes list/detail, bookings read, conversación/notices CRUD base, profile GET. No equivale a integración funcional móvil ni a producción.
- **Modificación de existentes:** 39 grupos de capacidad listados arriba con etiquetas `modificar`; un grupo puede tocar más de un endpoint.
- **Nuevas:** no se propone una ruta nueva obligatoria para el MVP demostrable en el árbol salvo endpoints de entrada de pago real/medios/acciones condicionadas a decisión; esas capacidades no deben iniciar antes de resolución. La gestión de finance se extiende al PATCH de evento existente.
- **Pendientes:** IA Studio/presupuesto IA, pagos evento, pago gateway, política cancelación/reprogramación, invitación/compartir, recordatorios delivery, recomendaciones, aliados, visita estadísticas y límites medios.

## Diferencia PR#54 vs checkout visual

La auditoría visual de la app usa 59 superficies del `origin/main` indicado en su propio encabezado; `docs/backend/ARQUITECTURA-FUNCIONAL-MOVIL.md` describe PR #54 con 55 destinos beta y 62 HTTP calls. La matriz usa los 59 requeridos por este encargo, usando el inventario de destino de auditoría visual y las dependencias/calls de PR#54. Las 5 APIs Retrofit actualmente presentes no convierten el resto de UI demo en endpoints consumidos.
