# Plan SDD backend VirGo: ejecucion integral

> **Correcciones de revisión (Rafa, 2026-12-03).**
>
> 1. Contraste actualizado contra `origin/main` (`9d92fd8`): 13 controladores, 69 acciones HTTP y 3 rutas transversales. El inventario de 92 rutas es un snapshot local; se distingue entre existente, código local por portar y nuevo/condicionado.
> 2. Fuente móvil cotejada: `origin/feat/mvp-tres-roles` (PR #54), 15 archivos Retrofit, 16 interfaces y 62 métodos HTTP.
> 3. Specs nuevos 106–110; 105 está reservado por PR #66 para push y la paginación pertenece a 103. Referencias cruzadas y cambios a 008, 009, 062, 069 y 070 corregidos.

Fecha 2026-12-03. Este plan acompaña `AUDITORIA_BACKEND_VIRGO.md`, `MATRIZ_TRAZABILIDAD_FRONTEND_BACKEND.md` y `PROPUESTA_CONTRATOS_API_VIRGO.md`. Estado observado es local. La constitución exige cuatro archivos por módulo (`spec.md`, `plan.md`, `task.md`, `check.md`), SDD atómico y gates 000/900/901/contrato datos antes de ejecutar tareas funcionales. La solicitud pide preparar specs, no implementarlos.

## 1. Recuento y clasificación del inventario

- **92 rutas** es el snapshot local auditado (89 acciones de 16 controllers + health/readiness/OpenAPI), no el conteo actual de main. `origin/main` `9d92fd8` tiene 69 acciones de controller y 3 rutas transversales (72); el inventario local ausente de main se etiqueta “portar/revalidar”, no “nuevo”. Ninguna ruta se considera desplegada por aparecer en el árbol.
- En el snapshot local: **35 suficientes**, **48 incompletas** y **9 pendientes de decisión**; no son conteos de `main`. La clasificación por source/port/new queda en `AUDITORIA_BACKEND_VIRGO.md`; no hay rutas nuevas obligatorias evidenciadas.
- **9 operaciones del snapshot local pendientes de decisión:** `POST /quotes/{id}/response` (fiscalidad), `/quotes/{id}/expire` (scheduler/policy de expiración), `POST /bookings/{id}/cancel` (refund policy), `POST /bookings/{id}/payments` (pasarela/conciliación), `POST /reviews` (booking elegible), `POST /assistant/messages` (provider/gasto), `GET /venues/{id}/stats`, `GET /providers/{id}/stats`, `GET /stats/overview` (fuente/definición de visits). Parte de estas no está en `main` y debe portarse/revalidarse; cada decisión bloquea solo su regla.
- Verificación de email ya está en `origin/main`; `014` es el spec previo. La obligatoriedad y la coordinación UX siguen siendo decisión de producto, no una nueva ruta pendiente de implementar.
- **Rutas nuevas:** cero para completar flujo base respaldado por specs/modelo. Candidatas condicionadas, no contadas como necesidad acordada: upload signed URLs, reschedule, invitations, reminder delivery, recommendations, AI Studio.
- **Existentes suficientes en el caso base:** catálogo público y detalle, CRUD de favoritos, lecturas básicas, CRUD de planificación, conversación/notices y provider catalog/profile. La cobertura completa aún depende de reglas y pruebas de propiedad.
- **Existentes con trabajo:** Auth/Users (recovery/session/privacy), venues (paginación/media/availability), providers (media/filters/agenda), Events (ownership/collaborators/finance), quotes (response line items/ownership/integridad), bookings (atomicidad/idempotencia/pago/cancel), reviews (eligibilidad), stats (periodos/fuente), lists (paginación), assistant/contact (availability/abuse).
- **Nuevos indispensables sin ruta alternativa:** no se confirma ninguno necesario para flujo MVP en el código actual. Los requests de medios, reprogramación, gateway, recomendaciones, recordatorios enviados, invitación y generación IA quedan condicionales porque la definición no está aprobada; no duplicar rutas existentes.
- **Operaciones con decisión:** cobro gateway, reembolso/cancelación, reprogramación, correo/verificación obligatoria, reminder delivery/timezone, invitation/acceptance, IA Studio/assistant spend, recommendation ranking, aliados y retención de contacto.

Las cantidades de grupo funcional no se suman como rutas únicas: una superficie puede consumir varias rutas y un grupo una sola operación.

## 2. Specs existentes: no duplicar

Conservar carpetas 003–097 para operaciones ya identificadas; revisar y actualizar diseño/estado/evidencias de las rutas. No reescribir especificaciones aprobadas de Móvil en repo móvil. Los IDs 098–099 y 900–906 son caching, colas, IaC, CI/CD, observabilidad, correo, medios, tareas e IA.

### Acciones de actualización en specs existentes

| Spec | Acción documental necesaria | Dependencia/estado de ejecución |
|---|---|---|
| 003,005,006,011–018 | Corregir contrato auth/user/recovery contra actual DTO/DB; incluir email en reset, revocación y política de verificación como decisión | 903 correo; 900/901/000 |
| 007,024–033 | Uniformar paging, DTO catalog/detail y disponibilidad/bloques; schema generado y propiedad | 010 contrato datos; 000/900/901 |
| 034–042 | Alinear filtros/provider DTO, visibilidad, galería y agenda con `providers/gigs` | 904 solo para media |
| 043–059 | Reglas de ownership, collaborator permission, schema del evento y PATCH parcial; `108` agrega `budgetPlan` y `externalPayments` según DTO móvil | 010; 000/900/901 |
| 008,060–065 | `POST /quotes` de PR #54 no envía `eventId`; validar destino; response de partidas requiere migración móvil coordinada | 010, 905 solo expiration programada |
| 009,066–071 | Request móvil omite `eventId`/`deposit` y usa `Idempotency-Key`; booking pending; separar ledger `107` de gateway; cancelación bloqueada por política | 010; Gateway condicionado |
| 072–077 | Eligibility review/bookings, ownership reply, rating consistency, test coverage; mantener edit/delete solo si política aprobada | decisión política edición si aplica |
| 078–080 | Period filters, fuente/definición de métricas y scope; visits no source | Scheduler 905 opcional |
| 084–092 | Participantes, paginación, unread state y notices in-app; push no incluido | 099 opcional |
| 093–096 | assistant inactive behavior/retention, contact abuse/retention, privacy | 906 aprobación gasto |
| 097 | mantener readiness DB/integraciones como operation/health dependiente | infra |

Actualización: agregar sección “situación verificada / contrato de checkout / cambios necesarios / no implementado” en specs relevantes, no sustituir CA útiles. Los specs pendientes deberán seguir Draft hasta que una persona apruebe spec/plan. `check.md` evidencia requerida; no marcar Cerrado sin despliegue.

## 3. Specs funcionales nuevos preparados

Cada módulo debe ser autocontenido, con contrato API, aceptación, seguridad, persistencia, unit/integration/security/contract tests, plan constitucional y check. Nuevos IDs 106–110: 100–104 existen en `main` y 105 está reservado por PR #66 para push; no colisionan con los módulos 000–105.

| ID / carpeta | Capacidad | Operación | Tipo/prioridad | Estado |
|---|---|---|---|---|
| 106-booking-idempotency-and-consistency | Hacer seguro POST booking existente | POST `/bookings` | Modificación P0 | Request móvil: `venueId`, `date`, `hours`, `quoteId?`; sin `eventId`/`deposit`; tras 000/900/901/010 |
| 107-booking-payment-ledger | Registrar pago manual sandbox de forma consistente | POST `/bookings/{id}/payments` | Modificación P0; no gateway | Listo bajo condición explícita: no cobrar/afirmar pago externo |
| 108-event-budget-update | Actualizar presupuesto y pagos externos del evento | PATCH `/events/{id}` | Modificación P1 | DTO PR #54; confirmar schema y semántica PATCH; sin nueva colección |
| 109-quote-response-items | Quote response line items alineados con schema | POST `/quotes/{id}/response` | Modificación P0 | Parcial: impuestos, límite temporal y depósito requieren decisiones puntuales; implementación base solo persiste schema válido con tax calculado acordado |
| 110-review-eligibility | Validar review y evitar abuso de booking | POST `/reviews` | Modificación P1 | Listo para especificar reglas probadas; no cambiar índices |

**Ajuste en 109:** la composición monetaria de impuestos queda como decisión documentada. Si equipo no la resuelve, ejecutar la parte que garantiza schema y cálculos base; la definición de tax queda bloqueada en un subcriterio, no se cambia DB.

## 4. Operaciones condicionadas, aisladas

No generan specs ejecutables que inventen términos comerciales. Al resolver decisión, crear spec atómico en siguiente ID libre:

1. Gateway de pago y webhook; separarlo de ledger sandbox. Requiere provider, firmas, eventos, idempotencia, reembolsos y credenciales.
2. Política de cancelación/reembolso; conserva cancel route, documenta tabla de elegibilidad/porcentajes, zona horaria y actor. Afecta solo 069/booking workflow.
3. Reprogramación; requiere quote/booking policy, disponibilidad y transacción, no puede inferirse.
4. Reset/recovery email delivery y verify: DB schema lista passwordResets; SES spec existe pero sender/policies/codes deben cerrar; no bloquea auth básica.
5. Reminder schedule; validar `events.reminders`, tarea/scheduler, timezone y delivery. Persistencia reminders en event puede ser ejecutable si se confirma update contract; envío no.
6. Invitations/collaboration acceptance; collaborators schema no modela pending invitation. Requiere producto/DB.
7. IA Studio/recommendation; output, personalization, budgets y fallback.
8. Venue/provider allies; campo venue allies existe pero ownership/association lifecycle no.
9. Media signed upload: 904 infra, límites file type/size/count, EXIF/deletion, ownership, orphan cleanup.

Cada una puede resolverse sin detener 106–110 ni auth/catálogos independientes.

## 5. Orden recomendado de ejecución

### Gates de plataforma (constitución II.2)

1. Verificar `000-arquitectura-base` cerrado y evidencias; `900-infraestructura-iac`, `901-pipeline-cicd` cerrados; `010-contrato-datos` y export de schema sin deriva. No inferir cierre desde texto: revisar check/status y CI.
2. Confirmar conectividad DB runtime, JWT, OpenAPI, ProblemDetails y tests sin tocar production.

### MVP flujo del cliente y marketplace

3. `005-auth-register`, `003-auth-login`, `004-auth-logout`, `013-refresh`, luego 006/015 perfil; recovery 011/012 condicionado correo y `014` decisión verificación.
4. `007`, `024–027`, `031–033` catálogo/venue; `034–042` providers independiente, `904` medios condicionado.
5. `043–059` eventos/colaboradores según ownership; `108` finance puede correr después de 043/045.
6. `008`, `060–065`; `109` respuesta estructurada; después `106` create booking y 009/066–069.
7. `107` registro ledger, luego 070/071. Pago real solo después de decisión gateway, no bloquea booking pending ni mocks de UI claramente sandbox.
8. `072–077`, incluyendo 110 review eligibility; `078–080` estadísticas con medida/policy definida.
9. `081–092` interacción/chat/notices; independientes después de auth. `096` contact; 093–095 solo cuando feature flag/provider/presupuesto de 906 aprobado.
10. Paginación: definida en `103-paginacion-listados`; extenderla a otros listados como cambio a ese spec, sin reintroducir un 105 duplicado.

Las fases 5–9 permiten paralelo por entidad después de gates; evitar que decisión sobre IA/pagos/media pause catálogo o planificación.

## 6. Definición de listo y calidad

- `spec.md` define propósito, request/response completo, auth/ownership, estados/errores, persistencia e acceptance criteria. Cada dato sin evidencia indica decisión y efecto.
- `plan.md`: Constitution Check; cambios exactos por capa; transacción/compensación y concurrencia; estrategia tests; no tocar schema o config funcional fuera de spec.
- `task.md`: tareas pequeñas con ID único (`T1061…` para módulo 106; secuencias propias), dependencia, responsable y comando/evidencia verificable.
- `check.md`: CA, cinco tipos (unit/integration/security/mutation/smoke), contract/OpenAPI, CI, PR, deploy, memoria; sin declarar evidencia por anticipado.
- En cada endpoint nuevo/alterado, verificar 400 boundary/boundary+1/1500 texto cuando aplique, autorización, RFC9457, `traceId`, idempotencia, compatibilidad de esquema y no filtración cross-user.
- OpenAPI generado en runtime es autoridad, no YAML especulativo. Agregar test del documento en ejecución del spec afectado.

## 7. Estatus de preparación

Los nuevos specs indican Borrador/pendiente aprobación constitucional de spec/plan; los artefactos se preparan para seleccionar tareas, no autorizan por sí solos implementación. La lista “listo para selección de ejecución” son 106, 107 (sandbox/manual), 108 y 110. Spec 109 listo en datos y flujo salvo decisión fiscal/tax; la paginación ya está en `103` (main). Condicionales anteriores bloqueados solo en su operación específica.
