# Plan SDD backend VirGo: ejecucion integral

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

Fecha 2026-12-02. Este plan acompaña `AUDITORIA_BACKEND_VIRGO.md`, `MATRIZ_TRAZABILIDAD_FRONTEND_BACKEND.md` y `PROPUESTA_CONTRATOS_API_VIRGO.md`. Estado observado es local. La constitución exige cuatro archivos por módulo (`spec.md`, `plan.md`, `task.md`, `check.md`), SDD atómico y gates 000/900/901/contrato datos antes de ejecutar tareas funcionales. La solicitud pide preparar specs, no implementarlos.

## 1. Recuento y clasificación del inventario

- **92 endpoints existentes**: 89 acciones de los 16 controllers, más `/health`, readiness y OpenAPI; diagnósticos ya están dentro de controllers. Ninguno se considera deployed por estar en árbol.
- Clasificación primaria de las 92 rutas: **35 existentes suficientes** para su necesidad backend base; **48 existentes pero incompletas**; **0 nuevas obligatorias** evidenciadas; **9 existentes pendientes de decisión**. Los números suman 92. “Suficiente” no afirma deploy ni cubre capacidades externas; las 9 pendientes se separan para no ocultar reglas abiertas.
- **9 endpoints existentes pendientes:** `POST /quotes/{id}/response` (fiscalidad), `/quotes/{id}/expire` (scheduler/policy de expiración), `POST /bookings/{id}/cancel` (refund policy), `POST /bookings/{id}/payments` (pasarela/conciliación), `POST /reviews` (booking elegible), `POST /assistant/messages` (provider/gasto), `GET /venues/{id}/stats`, `GET /providers/{id}/stats`, `GET /stats/overview` (fuente/definición de visits). Cada uno puede implementar su parte no bloqueada; la decisión solo bloquea la regla señalada.
- Verificación de email no existe como ruta de controller en el checkout; `014` es spec previo. Solo se convierte en nueva operación requerida si el equipo decide que la verificación es obligatoria o necesaria para UX. Por ahora no se cuenta como endpoint nuevo acordado.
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
| 043–059 | Reglas de ownership, collaborator permission, model event schema, event fields; PATCH partial semantics | 010; 000/900/901 |
| 008,060–065 | Quote provider/venue y response de líneas; existencia/propiedad de event; transiciones y expiration por job | 010, 905 solo expiration programada |
| 009,066–071 | Contrato idempotency 100; booking atomicity, estado pending; distinguir payment ledger de gateway; cancel refund bloqueada solo por política | 010; Gateway condicionado |
| 072–077 | Eligibility review/bookings, ownership reply, rating consistency, test coverage; mantener edit/delete solo si política aprobada | decisión política edición si aplica |
| 078–080 | Period filters, fuente/definición de métricas y scope; visits no source | Scheduler 905 opcional |
| 084–092 | Participantes, paginación, unread state y notices in-app; push no incluido | 099 opcional |
| 093–096 | assistant inactive behavior/retention, contact abuse/retention, privacy | 906 aprobación gasto |
| 097 | mantener readiness DB/integraciones como operation/health dependiente | infra |

Actualización: agregar sección “situación verificada / contrato de checkout / cambios necesarios / no implementado” en specs relevantes, no sustituir CA útiles. Los specs pendientes deberán seguir Draft hasta que una persona apruebe spec/plan. `check.md` evidencia requerida; no marcar Cerrado sin despliegue.

## 3. Specs funcionales nuevos preparados

Cada módulo debe ser autocontenido, con contrato API, aceptación, seguridad, persistencia, unit/integration/security/contract tests, plan constitucional y check. Nuevos IDs 106–110 (100–105 ya estaban ocupados en `main` y en el PR #66) no colisionan con 000–105 y mantienen 3 dígitos.

| ID / carpeta | Capacidad | Operación | Tipo/prioridad | Estado |
|---|---|---|---|---|
| 106-booking-idempotency-and-consistency | Hacer seguro POST booking existente | POST `/bookings` | Modificación P0 | Listo para ejecución tras 000/900/901/010 |
| 107-booking-payment-ledger | Registrar pago manual sandbox de forma consistente | POST `/bookings/{id}/payments` | Modificación P0; no gateway | Listo bajo condición explícita: no cobrar/afirmar pago externo |
| 108-event-budget-update | Actualizar presupuesto/budgetPlan existentes | PATCH `/events/{id}` | Modificación P1 | Listo cuando el schema actual confirma propiedades; sin nueva colección |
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
10. Paginación: ya implementada en `103-paginacion-listados` (en `main`); extenderla a otros listados como cambio a ese spec.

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
