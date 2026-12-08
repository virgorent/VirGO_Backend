# Arquitectura funcional móvil y backend de VirGo

| Campo | Valor |
|---|---|
| Fecha | 2026-11-29 |
| Ruta | `docs/backend/ARQUITECTURA-FUNCIONAL-MOVIL.md` (repositorio `virgorent/VirGO_Backend`) |
| Para | Rafa (APIs), Esaú (base de datos y despliegue) |
| Preparó | Karasu, con el recorrido de la app del PR móvil #54 (`feat/mvp-tres-roles`, commit `d2bd55f`) |
| Fuentes | Interfaces Retrofit y DTO de `VirGo-Movil/core/network`, `VirGo-Movil/docs/contrato-apis-pendientes.md` (Cesar), controladores de `VirGO_Backend` (`main` y PR #39) y `VirGo-API/db/schema/*.json` |

Este documento dice **qué tiene que existir en el backend para que cada pantalla de la app funcione**: la
ruta, quién puede llamarla, qué recibe, qué devuelve, qué colección toca y las reglas que hay que cumplir. Cada
endpoint nuevo sigue el flujo SDD: spec en `VirGo-API/specs/NNN-…`, aprobación, implementación, pruebas, PR.


## Índice

- **Parte I · La app móvil:** A. Stack y arquitectura · B. Mapa de navegación · C. Inventario por pantalla (datos, acciones, validaciones, estados, endpoints) · D. Funciones simuladas o incompletas
- **Parte II · Backend:** 0. Estado actual · 1. Reglas globales · 2. Endpoints por módulo · 3. Mapa pantalla → endpoints · 4. Modelo de datos · 5. Decisiones pendientes · 6. Orden de implementación · 7. Ajustes en la app
- **Parte III · Matriz de trazabilidad:** pantalla → acción → endpoint → colección → estado

---

# Parte I · La app móvil

## A. Stack y arquitectura

| Aspecto | Detalle |
|---|---|
| Lenguaje y UI | Kotlin, Jetpack Compose (Material 3) |
| Módulos | `:app` (pantallas y navegación) · `:core:domain` (modelos, casos de uso, validaciones) · `:core:data` (repositorios) · `:core:network` (Retrofit, DTO) · `:core:datastore` (sesión cifrada) · `:core:designsystem` · `:core:common` · `:core:testing` |
| Patrón | MVVM con flujo unidireccional: cada pantalla tiene un `ViewModel` que expone un `UiState` inmutable |
| Red | Retrofit + OkHttp + kotlinx.serialization (JSON `camelCase`); `Authorization: Bearer` agregado por interceptor; `X-Correlation-Id` por petición |
| Sesión | Token cifrado (DataStore + Tink con llave del Android Keystore), vida máxima 15 min, **sin refresh**: al vencer, vuelve a iniciar sesión |
| Rol | Viene de la sesión validada (`user.role` del login); cada rol solo navega a sus pantallas |
| Errores | `401` cierra la sesión; `403` y `404` muestran mensaje claro; `400` pinta errores por campo (`errors`); red y `5xx` ofrecen «Reintentar» sin perder lo escrito |
| URL | Release: `VIRGO_API_BASE_URL` (HTTPS obligatorio). Debug: `local.properties` o `http://10.0.2.2:5122/` |

## B. Mapa de navegación

```text
Visitante ─┬─ Inicio de visitante (catálogo) ──► Detalle del salón (VenueDetailRoute)
           ├─ Iniciar sesión ──► Recuperar contraseña
           └─ Crear cuenta (con salón preseleccionado opcional, RegisterRoute(venueId))
                 │
           Login correcto ──► HomeRoute ──► espacio según el rol
```

| Rol | Pestañas inferiores | Pantallas secundarias (con flecha ←) |
|---|---|---|
| Cliente | Explorar · Favoritos · IA Studio · Mi Evento · Perfil | Detalle del salón, Opiniones, Escribir reseña, Recomendados, Solicitar cotización, Mis cotizaciones, Detalle de cotización, Reservar, Comprobante, Mis reservaciones, Administrar reservación, Proveedores, Detalle del proveedor, Comparar, Presupuesto, Presupuesto IA, Pagos, Invitados, Invitación, Pendientes, Recordatorios, Cronograma, Compartir evento, Asistente IA, Mensajes, Conversación, Notificaciones, Ayuda |
| Propietario | Inicio · Calendario · Solicitudes · Mensajes · Perfil | Mis salones, Editar salón (asistente por pasos), Detalle de solicitud, Precios, Montajes, Pagos, Estadísticas, Reseñas, Aliados, Notificaciones, Ayuda |
| Proveedor | Inicio · Agenda · Solicitudes · Mensajes · Perfil | Mi servicio, Galería, Zonas de cobertura, Detalle de solicitud, Reseñas, Estadísticas, Notificaciones, Ayuda |

## C. Inventario por pantalla

Columnas: **datos** que muestra · **acciones** · **validaciones** en la app (el backend debe validar lo mismo) ·
**estados** que maneja (C = carga, E = error con «Reintentar», V = vacío, P = «llegará pronto») · **endpoints**.

### C.1 Acceso

| Pantalla | Datos | Acciones | Validaciones | Estados | Endpoints |
|---|---|---|---|---|---|
| Inicio de visitante | Salones con distancia, mapa por radio (2/5/10 km), vista previa | Elegir radio, abrir salón, iniciar sesión, crear cuenta | — | C, E, V | `GET /venues` |
| Crear cuenta | — | Registrar con rol (cliente, propietario, proveedor) | Nombre ≥ 3; correo válido; teléfono 10 dígitos; contraseña ≥ 8 | C, E (red, `409` correo existente) | `POST /auth/register` |
| Iniciar sesión | — | Entrar, ir a recuperar o a registro | Correo válido; contraseña ≥ 8 | C, E (credenciales, red, tiempo, servidor) | `POST /auth/login` |
| Recuperar contraseña | — | Pedir código, escribir código y nueva contraseña | Código de 6 dígitos, vence en 15 min; contraseñas iguales y ≥ 8 | E (código incorrecto, vencido) | ⚠️ **Hoy simulado en el teléfono** (genera `demoCode`); debe usar `POST /auth/password/forgot` y `/reset` (ver Parte I-D) |

### C.2 Cliente

| Pantalla | Datos | Acciones | Validaciones | Estados | Endpoints |
|---|---|---|---|---|---|
| Explorar | Salones (lista/mapa), filtros, recomendados, avisos sin leer | Filtrar, ♥, abrir salón | Presupuesto e invitados > 0; fecha `dd/mm/aaaa` | C, E, V | `GET /venues`, `GET/POST/DELETE /favorites`, `GET /notices` |
| Detalle del salón | Fotos, descripción, zona, capacidad, horas mínimas, precio, servicios, calificación | Cotizar, reservar, ♥, opiniones | — | C, E | `GET /venues/:id` (+ `GET /venues/:id/availability`, `GET /venues/:id/reviews`) |
| Solicitar cotización | Salón | Enviar solicitud | Tipo de evento requerido; fecha requerida y futura; invitados ≥ 1; mensaje ≤ 1000 | C, E (`403`, `404`, `400` por campo, red) | `GET /venues/:id`, `POST /quotes` |
| Mis cotizaciones · Detalle | Estado, respuesta (total, anticipo, nota) | Abrir detalle, aceptar o rechazar | — | C, E, V | `GET /quotes`, `GET /quotes/:id`, `POST /quotes/:id/accept|reject` |
| Reservar | Salón, total, anticipo | Confirmar reserva (sin cobro) | Fecha requerida y futura; horas ≥ 1 y ≥ horas mínimas del salón | C, E (`403`, `404`, `409`, red sin duplicar) | `GET /venues/:id`, `POST /bookings` (`Idempotency-Key`) |
| Comprobante · Mis reservaciones · Administrar | Folio, salón, fecha, horas, total, anticipo, estado | Ver comprobante, buscar por folio | Folio `VG-AAAA-NNNN` antes de llamar | C, E, V | `GET /bookings`, `GET /bookings/:id`, `GET /bookings/by-folio/:folio` |
| Mi Evento | Eventos y su detalle | Crear, editar, abrir accesos | Nombre requerido ≤ 100; tipo requerido; fecha requerida y futura; invitados y horas enteros ≥ 1; presupuesto con ≤ 2 decimales | C, E, V | `GET/POST /events`, `GET/PATCH /events/:id` |
| Invitados | Lista con estado, mesa, acompañantes | Agregar, editar, borrar | Nombre ≤ 100; teléfono ≤ 16; acompañantes ≥ 0; mesa ≤ 20 | C, E, V | `…/events/:id/guests` |
| Invitación · Compartir | Datos del evento | Compartir por el menú del teléfono | — | — | (sin API) |
| Pendientes · Recordatorios · Cronograma | Tareas con fecha | Agregar, marcar, borrar | Título ≤ 150; fecha requerida | C, E, V | `…/events/:id/tasks` |
| Presupuesto · Presupuesto IA | Plan por categoría | Elegir preferencias, editar montos, guardar | Montos ≥ 0 | C, E, P | `GET/PATCH /events/:id` (`budgetPlan`) |
| Pagos | Pagos externos y totales | Registrar pago | Concepto ≤ 150; monto > 0 (2 decimales); fecha no futura | C, E, V, P | `GET/PATCH /events/:id` (`externalPayments`) |
| IA Studio | Mesas, personal (cálculo local), ideas | Cambiar invitados y distribución, pedir ideas | Invitados 1–2000 | C, E, V, P | `GET /events`, `GET /venues/:id`, `POST /ai/ideas` |
| Asistente IA | Conversación | Preguntar | Texto ≤ 500 | E, P (no conectado) | `POST /assistant/messages` |
| Proveedores · Detalle · Comparar | Catálogo por categoría, paquetes, reseñas | Filtrar, comparar 2–3, cotizar | — | C, E, V, P | `GET /providers`, `GET /providers/:id`, `GET /providers/:id/reviews`, `POST /quotes` |
| Opiniones · Escribir reseña | Reseñas y promedio | Calificar | Estrellas 1–5; texto ≥ 5 y ≤ 1000 | C, E, V, P | `GET /venues/:id/reviews`, `POST /reviews` |
| Favoritos | Salones guardados | Quitar | — | C, E, V, P | `GET /favorites`, `DELETE /favorites/…` |
| Mensajes · Conversación | Conversaciones, mensajes | Abrir, escribir, iniciar con un salón | Texto ≤ 1000 | C, E, V, P | `/conversations…` |
| Notificaciones | Avisos | Ver | — | V, P | `GET /notices` |
| Perfil | Nombre, correo, teléfono, verificación | Cerrar sesión, borrar cuenta (con confirmación) | — | C, E («No disponible» si falla) | `GET /users/me`, `POST /auth/logout`, `DELETE /users/me` |
| Ayuda | Preguntas frecuentes | Buscar, contactar | — | — | (sin API) |

### C.3 Propietario de salón

| Pantalla | Datos | Acciones | Validaciones | Estados | Endpoints |
|---|---|---|---|---|---|
| Inicio | Salones, solicitudes nuevas, próximas reservaciones | Ir a secciones | — | C, E, V | `GET /venues/mine`, `GET /quotes`, `GET /bookings` |
| Mis salones | Salones con estado (borrador, publicado) | Registrar, editar, publicar, despublicar, eliminar | — | C, E, V | `GET /venues/mine`, `POST /venues/:id/publish`, `POST /venues/:id/unpublish`, `DELETE /venues/:id` |
| Editar salón (asistente) | Formulario por pasos | Guardar borrador, publicar/despublicar | Nombre ≥ 3 y ≤ 100; nombre corto ≤ 20; descripción 20–2000; dirección 5–200; zona requerida; capacidad 10–5000; precio > 0; servicios 1–100 caracteres | C, E (`403`, `404`, `400`, red), P (fotos) | `POST /venues`, `PATCH /venues/:id`, `POST /venues/:id/publish`, `POST /venues/:id/unpublish` |
| Calendario | Mes con días reservados y bloqueados | Bloquear y desbloquear un día | Motivo requerido; nota ≤ 200 | C, E (día ya no libre, salón ya no existe), V | `GET /venues/mine`, `GET /bookings`, `GET /venues/:id/availability`, `POST/DELETE …/blocks` |
| Solicitudes · Detalle | Pestañas nuevas/respondidas; datos del cliente y del evento | Responder | Total requerido > 0; anticipo ≤ total; nota ≤ 1000 | C, E (ya respondida, `403`, `404`, `400`), V | `GET /quotes`, `GET /quotes/:id`, `POST /quotes/:id/response` |
| Precios · Montajes | Precio base, mínimos, % fin de semana y temporada, montajes | Guardar | Porcentajes 0–100 | C, E, P (plano) | `GET /venues/mine`, `PATCH /venues/:id` |
| Pagos · Estadísticas | Anticipos; solicitudes, reservas y conversión por mes | Cambiar meses | — | C, E, V | `GET /bookings`, `GET /quotes` |
| Reseñas | Reseñas por salón | Responder | Respuesta ≥ 3 caracteres | C, E, V, P | `GET /venues/:id/reviews`, `POST /reviews/:id/reply` |

### C.4 Proveedor

| Pantalla | Datos | Acciones | Validaciones | Estados | Endpoints |
|---|---|---|---|---|---|
| Inicio | Resumen | Ir a secciones | — | C, E, P | `GET /providers/me`, `GET /quotes`, `GET /providers/me/gigs` |
| Mi servicio · Galería · Zonas | Negocio, categoría, descripción, precio, paquetes, zonas | Guardar, publicar | Nombre ≥ 3; descripción ≥ 20 | C, E, P | `GET /providers/me`, `POST /providers`, `PATCH /providers/me` |
| Agenda | Semana con servicios | Agregar o editar servicio | Evento, fecha y hora de inicio < fin | C, E, V, P | `…/providers/me/gigs` |
| Solicitudes | Cotizaciones recibidas | Responder | Igual que el propietario | C, E, V | `GET /quotes`, `POST /quotes/:id/response` |
| Reseñas · Estadísticas | Reseñas, paquetes, métricas | Responder | — | C, E, P | `GET /providers/:id/reviews`, `POST /reviews/:id/reply` |

## D. Funciones simuladas o incompletas en la app

| Función | Situación | Qué hace falta |
|---|---|---|
| **Recuperar contraseña** | La app **genera el código en el teléfono** (`demoCode`); no llama a la API | Backend §2.2 y que la app use `forgot`/`reset` con `email` |
| Acceso con Google y Apple | Botones «llegará en una próxima versión» | Fuera del MVP |
| Fotos de salones, plano, galería del proveedor | «Se podrán agregar pronto» | `POST /uploads` (§2.14) |
| IA Studio: mesas y personal | Cálculo local con reglas fijas | Nada (no necesita API) |
| IA Studio: ideas · Asistente | «Llegará pronto» / «no está conectado» | Apagado por costo; que la app trate el `503` |
| Proveedores, favoritos, mensajes, reseñas, avisos, presupuesto y pagos | Pantallas hechas, muestran «llegará pronto» si el servidor responde 404 | Endpoints de la Parte II |
| Cobro de anticipos | Se reserva sin cobro (`pending_payment`) | Pasarela de pago (fuera del MVP) |
| Textos «VirGo · Beta» y «muestra» | Visibles en varias pantallas | Pase de UX antes de producción |

---

# Parte II · Backend
## 0. Estado actual en una tabla

**Leyenda:** ✅ en producción · 🟡 en `main` del backend, falta desplegar · 🔵 en el PR #39 (abierto) · ⏳ por construir

| Módulo | Estado | Comentario |
|---|---|---|
| Registro, login, logout, `users/me` (GET y DELETE), perfil público | ✅ | Registro con rol `owner`/`provider` es 🟡 (#44) |
| Recuperar contraseña y verificar correo | ⏳ | La app ya llama a `/auth/password/forgot` y `/reset` (hoy 404). Ver §2.2 |
| Catálogo de salones `GET /venues` | ✅ | Hoy devuelve 0 salones publicados |
| Detalle, alta, edición y publicación de salones; disponibilidad y bloqueos | 🟡 | PR #38 en `main`, sin desplegar |
| Crear cotización `POST /quotes` y reserva `POST /bookings` | ✅ | |
| Leer y responder cotizaciones; aceptar, rechazar, expirar | 🔵 | |
| Leer reservas y buscar por folio | 🔵 | |
| Eventos, invitados y pendientes | 🔵 | |
| Presupuesto y pagos del evento | ⏳ | Extensión de `PATCH /events/:id` |
| Favoritos, mensajes, reseñas, avisos | ⏳ | |
| Precios por temporada y montajes del salón | ⏳ | `PATCH /venues/:id` responde 200 pero no guarda esos campos |
| Proveedores (perfil, catálogo, agenda, cotizar a proveedor) | ⏳ | El rol proveedor está casi vacío por esto |
| Subir fotos | ⏳ | Requiere S3 (ya existe el bucket de la landing; usar uno propio) |
| Asistente e ideas con IA | ⏳ apagado | Decisión de Rafa: Bedrock deshabilitado, responder `503` (§2.15) |

**Prioridad 0:** fusionar el PR #39 y **desplegar** `main`. Producción hoy tiene 11 rutas; la app de Play y la del
PR #54 necesitan más de 40.

---

## 1. Reglas para todos los endpoints

| Tema | Regla |
|---|---|
| Base | `https://<api>/api/v1`, JSON en `camelCase`. |
| Autenticación | `Authorization: Bearer <JWT>` (15 min). `401` sin token, vencido o revocado (la sesión vive en `sessions`). |
| Roles | `client`, `owner`, `provider` en el claim de rol. `[Authorize(Roles = …)]`. Rol equivocado: `403`. |
| Propiedad | Toda consulta filtra por el `userId` del token. Si el recurso no existe **o es de otra persona**: `404` (no revelar cuál). |
| Errores | Problem Details (`type`, `title`, `status`, `traceId`); validación: `400` con `errors` por campo. Nunca `500` por datos del usuario. |
| IDs | UUID v4 en texto (`_id` string). Los IDs nunca se aceptan del cliente para crear, salvo los de `externalPayments` (§2.7). |
| Fechas | Día: `yyyy-MM-dd`. Fecha-hora: ISO 8601 en UTC. La app convierte a hora local. |
| Montos | Número en MXN (Decimal128 en Mongo). Nunca `double` para sumar dinero en el servidor. |
| Listas | `{ "data": [...] }`. Si crece, `?limit=` (máx. 50) y `?before=` (cursor). |
| Longitudes | Las de `db/schema/*.json` (`maxLength`). Un texto de 1 500 caracteres en un campo de 100 da `400`. |
| Idempotencia | `POST /bookings` exige `Idempotency-Key`; misma llave y mismo usuario devuelven la misma reserva. |
| Límites de uso | Login, recuperar contraseña, mensajes e IA con *rate limit* por usuario e IP (`429` con `Retry-After`). |
| Logs | Sin contraseñas, tokens, códigos, correos ni teléfonos. Incluir `traceId` y `X-Correlation-Id`. |
| CORS | No aplica (app nativa). La landing no llama a la API. |

---

## 2. Endpoints por módulo

Formato de cada endpoint: **Método y ruta · rol · estado** → petición → respuesta → reglas → colecciones.

### 2.1 Autenticación y sesión

| Método y ruta | Rol | Estado |
|---|---|---|
| `POST /auth/register` | público | ✅ (rol owner/provider 🟡) |
| `POST /auth/login` | público | ✅ |
| `POST /auth/logout` | autenticado | ✅ (`204`) |
| `POST /auth/password/forgot` | público | ⏳ |
| `POST /auth/password/reset` | público | ⏳ |
| `POST /auth/verify/send` | autenticado | ⏳ (opcional para la demo) |
| `POST /auth/verify` | autenticado | ⏳ (opcional para la demo) |

**Register** → `{ name, email, password, phone, role }` → `201 { id, name, email, phone, role, isVerified }`.
`role` ∈ `client|owner|provider` (nunca `admin`). `409` si el correo existe. Contraseña con hash (BCrypt/Argon2).

**Login** → `{ email, password, device? }` → `200 { accessToken, tokenType, expiresIn, refreshToken, refreshTokenExpiresAt, user: { id, name, email, role } }`.
Bloqueo temporal tras intentos fallidos (`failedLoginCount`, `lockoutEndsAt` en `users`). Crea fila en `sessions`.

### 2.2 Recuperar contraseña y verificar correo (pedido por Rafa)

**`POST /auth/password/forgot`** → `{ email }` → **siempre `202`** con el mismo cuerpo, exista o no la cuenta
(no revelar correos registrados).

- Si la cuenta existe: generar **código de 6 dígitos**, guardar solo su **hash** en `passwordResets`
  (`userId` único, `codeHash`, `expiresAt` = ahora + 15 min, `attempts` = 0) y enviarlo por correo.
- Un nuevo pedido **reemplaza** el código anterior. Máximo **3 envíos por hora** por correo (`429`).

**`POST /auth/password/reset`** → hoy la app manda `{ code, password }`.

> ⚠️ **Cambio necesario en la app:** con solo el código no se sabe de qué cuenta es, y 6 dígitos se pueden adivinar.
> Pedir también el correo: `{ email, code, password }`. Avisar a Cesar.

- Validar: código vigente, hash coincide, `attempts` < 5 (cada fallo suma 1; al llegar a 5 se invalida).
- Éxito: actualizar `passwordHash`, borrar el `passwordResets`, **revocar todas las sesiones** del usuario
  (`sessions.revokedAt`) → `204`. Error genérico `400 { "title": "Código inválido o vencido" }`.

**Verificación de correo (opcional para la demo):** `POST /auth/verify/send` (mismo esquema de código, colección
propia o `purpose` en `passwordResets`) y `POST /auth/verify { code }` → `isVerified = true`. Recomendación:
**no obligatoria** para iniciar sesión por ahora. La app aún **no tiene pantalla** para esto; si se aprueba, se agrega.

**Envío de correos (decisión pendiente, ver §5):** SMTP de una cuenta de Gmail exclusiva con contraseña de
aplicación, o Amazon SES. La credencial vive **solo** en SSM Parameter Store / GitHub Secrets, nunca en Git ni en el chat.

### 2.3 Usuarios

| Método y ruta | Rol | Estado | Notas |
|---|---|---|---|
| `GET /users/me` | autenticado | ✅ | `{ id, name, email, phone, role, isVerified }` |
| `DELETE /users/me` | autenticado | ✅ | `204`; borra o anonimiza datos y revoca sesiones |
| `GET /users/:id/public` | público | ✅ | Solo nombre y datos públicos |
| `PATCH /users/me` | autenticado | ⏳ | Editar perfil: `{ name?, phone?, city?, defaultGuests? }`. El correo **no** se cambia aquí |

### 2.4 Salones (catálogo y propietario)

| Método y ruta | Rol | Estado | Pantallas |
|---|---|---|---|
| `GET /venues?zone=&category=` | público | ✅ | Inicio de visitante, Explorar, Recomendados |
| `GET /venues/:id` | público | 🟡 | Detalle del salón, Cotizar, Reservar, IA Studio |
| `GET /venues/mine` | owner | 🟡 | Inicio, Mis salones, Calendario, Precios, Montajes |
| `POST /venues` | owner | 🟡 | Registrar salón (borrador) |
| `PATCH /venues/:id` | owner del salón | 🟡 (incompleto) | Editar salón, Precios, Montajes |
| `POST /venues/:id/publish` | owner del salón | 🟡 | Publicar → `{ id, status }` |
| `POST /venues/:id/unpublish` | owner del salón | 🟡 | Despublicar publicado a draft → `{ id, status }` |
| `DELETE /venues/:id` | owner del salón | 🟡 | Baja lógica; 409 si conserva reservas activas |
| `POST /venues/:id/unpublish` | owner del salón | 🟡 | Despublicar `published → draft` → `{ id, status }` |
| `DELETE /venues/:id` | owner del salón | 🟡 | Baja lógica terminal; 409 si hay reservas activas |

**Respuesta del catálogo** (`VenueDto`): `id, name, shortName, zone, capacity, price { baseAmount, unit }, categories[], photos[] (URL), rating { average, count }, location { type: "Point", coordinates: [lng, lat] }`. Solo `status = published`.

**Detalle** (`VenueDetailDto`): lo anterior más `description, address, minimumHours, amenities[], verified`.
Falta agregar para Precios/Montajes: `price.weekendPct, price.highSeasonPct, price.highSeasonMonths[], setups { banquet, auditorium, cocktail }, floorPlanUrl, services[]`.

**Crear** (`POST /venues`) → `{ name, shortName, description, address, zone, capacity, price { base, unit, minHours }, services [{ name, included, price }], categories[], amenities[] }` → `201` con `status = draft`.
`zone` y `categories` limitados a los valores del esquema; `shortName` ≤ 20.

**Editar** (`PATCH /venues/:id`) → cualquier subconjunto de lo anterior **más**:

```json
{ "price": { "base": 3500, "unit": "hour", "minHours": 5, "weekendPct": 15, "highSeasonPct": 20, "highSeasonMonths": [11, 12] },
  "setups": { "banquet": 200, "auditorium": 250, "cocktail": 300 },
  "floorPlanUrl": "https://…", "photos": [{ "url": "https://…", "order": 0 }] }
```

- `weekendPct` y `highSeasonPct` 0–100; meses 1–12 sin repetir; montajes ≥ 0.
- Hoy responde `200` y **no guarda** `weekendPct`, `highSeasonPct`, `highSeasonMonths` ni `setups`: **corregir**.
- ⚠️ En la app, `VenueSetupsRequestDto` está **vacío** y `VenuePricingRequestDto` no manda los porcentajes: avisar a Cesar para que la app los envíe.

**Publicar**: valida que tenga nombre, dirección, zona, capacidad, precio y al menos una foto → `status = published` (o `review` si se decide moderar).

### 2.5 Disponibilidad y bloqueos

| Método y ruta | Rol | Estado |
|---|---|---|
| `GET /venues/:id/availability?from=yyyy-MM-dd&to=yyyy-MM-dd` | público | 🟡 |
| `POST /venues/:id/blocks` | owner del salón | 🟡 |
| `DELETE /venues/:id/blocks/:blockId` | owner del salón | 🟡 |

- Respuesta: `{ "data": [ { "id", "date", "kind": "blocked|booked", "reason": "maintenance|own_event|other", "note" } ] }`. **Incluir el `id`** de cada bloqueo (sin él, la app no puede desbloquear).
- Rango máximo 366 días inclusivos (corrección en el PR #54 del backend, **abierto**).
- Bloquear → `{ date, reason, note? }` → `201`; `409` si ese día ya está reservado.
- Una reserva confirmada crea un `venueDates` con `kind = booked` y `bookingId`.

### 2.6 Cotizaciones

| Método y ruta | Rol | Estado | Pantallas |
|---|---|---|---|
| `POST /quotes` | client | ✅ | Solicitar cotización (a salón y a proveedor) |
| `GET /quotes` | client y owner/provider | 🔵 | Mis cotizaciones · Solicitudes del propietario/proveedor · Inicio y Estadísticas |
| `GET /quotes/:id` | parte involucrada | 🔵 | Detalle de cotización · Detalle de solicitud |
| `POST /quotes/:id/response` | owner/provider destinatario | 🔵 | Responder solicitud |
| `POST /quotes/:id/accept` · `/reject` | client | 🔵 | Detalle de cotización |
| `POST /quotes/:id/expire` | sistema | 🔵 | (worker) |

**Crear** → `{ target: { type: "venue|provider", id }, eventType, eventDate, guests, message? }` → `201 QuoteDto`.
- `eventType` ∈ `Boda|XV años|Cumpleaños|Corporativo|Otro`; `eventDate` futura; `guests` > 0.
- ⏳ Aceptar `target.type = "provider"` (hoy solo salones).

**Lista**: el cliente ve las que envió; el propietario, las dirigidas a **sus** salones; el proveedor, las suyas.

**`QuoteDto`**: `id, clientName, targetId, targetType, targetName, eventType, eventDate, guests, message, status (sent|answered|accepted|rejected|expired), response { total, deposit, message }, createdAt`.

**Responder** → `{ total, deposit?, message? }` → `status = answered`.
> ⚠️ El esquema guarda `response { items, note, subtotal, tax, total, validUntil, answeredAt }`; la app usa
> `deposit` y `message`. Mapear `message ↔ note` y **agregar `deposit`** al esquema (o calcularlo como % fijo).

**Máquina de estados:** `sent → answered → accepted|rejected`; `sent|answered → expired` (worker, p. ej. 7 días sin respuesta o al pasar `validUntil`). Solo el cliente acepta o rechaza; solo el destinatario responde.

### 2.7 Reservaciones

| Método y ruta | Rol | Estado | Pantallas |
|---|---|---|---|
| `POST /bookings` (`Idempotency-Key`) | client | ✅ | Reservar |
| `GET /bookings` | client y owner | 🔵 | Mis reservaciones · Inicio, Calendario y Pagos del propietario |
| `GET /bookings/:id` | parte involucrada | 🔵 | Comprobante · Administrar reservación |
| `GET /bookings/by-folio/:folio` | client | 🔵 | Buscar por folio |

**Crear** → `{ venueId, date, hours, quoteId? }` → `201 BookingDto`.
- Si viene `quoteId`: usar el **total cotizado** y marcar la cotización `accepted`; una cotización no genera dos reservas.
- Sin cotización: `total = price.base × hours` (+ % de fin de semana/temporada si aplica); `deposit` = % fijo (definir, p. ej. 30 %).
- `409` si la fecha está bloqueada o reservada. `status = pending_payment` (MVP: **sin cobro** en la app).
- **Folio** `VG-AAAA-NNNN` con contador atómico en `counters` (`_id = "booking-2026"`, `findOneAndUpdate $inc`).
- Nunca exponer `clientId` ni `idempotencyKey` en la respuesta.

**`BookingDto`**: `id, folio, venueId, venueName, date, hours, total, deposit, status (pending_payment|confirmed|cancelled), createdAt, clientName` (este último solo para el propietario).

Fuera del MVP: cancelar con reembolso, reprogramar y cobro real (requieren spec y pasarela).

### 2.8 Eventos del cliente («Mi Evento»)

| Método y ruta | Rol | Estado |
|---|---|---|
| `GET /events` · `POST /events` | client | 🔵 |
| `GET /events/:id` · `PATCH /events/:id` | dueño del evento | 🔵 (falta presupuesto y pagos) |
| `GET/POST /events/:id/guests` · `PATCH/DELETE /events/:id/guests/:guestId` | dueño | 🔵 |
| `GET/POST /events/:id/tasks` · `PATCH/DELETE /events/:id/tasks/:taskId` | dueño | 🔵 |

**Evento** → `{ name, eventType, date, guests, budget, hours, venueId? }` → `EventDto { id, name, eventType, date, guests, budget, hours, venue { venueId, name }, externalPayments[] }`.

**⏳ Presupuesto y pagos (Presupuesto, Presupuesto IA y Pagos):** extender `PATCH /events/:id` y `GET /events/:id`:

```json
{ "budgetPlan": { "Salón": 60000, "Banquete": 45000, "Decoración": 18000, "Música": 12000, "Otros": 15000 },
  "externalPayments": [ { "id": "uuid", "concept": "Anticipo DJ", "amount": 3000, "status": "completed", "paidAt": "2026-11-20T00:00:00Z" } ] }
```

- `budgetPlan`: categoría → monto ≥ 0; máximo 12 categorías de hasta 40 caracteres.
- `externalPayments`: la app manda **la lista completa** (reemplaza); `id` UUID generado por la app; `concept` ≤ 150; `amount` > 0; `status` ∈ `completed|pending|failed|refunded`.
- `GET` devuelve ambos campos (vacíos si no hay).

**Invitados** → `{ name, phone, companions, status (confirmed|pending|declined), table? }`; `phone` ≤ 16 (requerido por el esquema), `companions` 0–20, `table` ≤ 20.
**Pendientes** → `{ title, dueDate, done }`; `title` ≤ 150.

Solo el dueño (o un colaborador, cuando exista «Compartir evento») ve y edita. Borrar el evento borra sus invitados y pendientes.

### 2.9 Favoritos — ⏳

| Método y ruta | Rol | Respuesta |
|---|---|---|
| `GET /favorites` | client | `200 { data: [ { targetType, targetId, name, photoUrl, rating } ] }` |
| `POST /favorites` | client | `201` (o `200` si ya existía) |
| `DELETE /favorites/:targetType/:targetId` | client | `204` (o `404`) |

- `targetType` ∈ `venue|provider`. El servidor **toma `name`, `photoUrl` y `rating` del salón o proveedor** (no confiar en lo que mande la app; el esquema los exige).
- Índice único `{ userId, targetType, targetId }`.

### 2.10 Mensajes (cliente ↔ salón o proveedor) — ⏳

| Método y ruta | Rol | Respuesta |
|---|---|---|
| `GET /conversations` | client, owner, provider | `200 { data: [Conversation] }`, más reciente primero |
| `POST /conversations` `{ target: { type, id }, text }` | client | `201` la nueva o `200` la existente (una por cliente y destino) |
| `GET /conversations/:id/messages?before=ISO&limit=30` | participante | `200 { data: [Message] }`, más antiguo primero |
| `POST /conversations/:id/messages` `{ text }` | participante | `201 Message` |

- `Conversation`: `{ id, target { type, id, name }, clientName, lastMessage (≤200), lastAt, unread }`.
- `Message`: `{ id, text (1–1000), sentAt, mine }`; `mine` lo calcula el servidor con el token.
- El propietario ve las de sus salones (`targetUserId`). Al enviar: actualizar `lastMessage`/`lastAt` y crear un **aviso** al otro.
- Leer mensajes marca `readAt`; `unread` = mensajes del otro sin `readAt`.

### 2.11 Reseñas — ⏳

| Método y ruta | Rol | Respuesta |
|---|---|---|
| `GET /venues/:id/reviews` · `GET /providers/:id/reviews` | público | `200 { rating, count, data: [Review] }` |
| `POST /reviews` `{ targetType, targetId, bookingId, stars, text }` | client | `201`; `409` si ya calificó; `403` si la reserva no es suya o no ha pasado |
| `POST /reviews/:id/reply` `{ text }` | owner/provider del destino | `200` (crea o edita la respuesta) |

- `stars` 1–5, `text` ≤ 1000. Guardar recalcula `rating { average, count }` del salón o proveedor.
- ⚠️ `db/schema/reviews.json` **no tiene propiedades definidas** (solo índices): completarlo (`_id, targetType, targetId, authorId, authorName, bookingId, stars, text, reply { text, at }, createdAt`).
- ⚠️ La app manda `CreateReviewDto { targetId, bookingId, stars, text }` **sin `targetType`**: alinear con Cesar.

### 2.12 Proveedores — ⏳ (lo que más pantallas destraba)

| Método y ruta | Rol | Pantallas |
|---|---|---|
| `GET /providers?category=` | público | Proveedores, Comparar |
| `GET /providers/:id` | público | Detalle del proveedor |
| `GET /providers/me` | provider | Inicio, Mi servicio, Galería, Zonas |
| `POST /providers` | provider | Alta del perfil (1 por usuario) |
| `PATCH /providers/me` | provider | Mi servicio, Zonas, publicar (`status`) |
| `GET /providers/me/gigs` · `POST` · `PATCH /providers/me/gigs/:id` | provider | Agenda |
| `GET /providers/:id/reviews` | público | Reseñas del proveedor |

**`ProviderDto`**: `id, businessName, category (Catering|Música|Fotografía|Decoración|Mobiliario), description, pricing (per_person|per_event), responseTime, coverUrl, packages [{ id, name, price, includes }], gallery [{ url, order }], zones[], status (draft|published), rating { average, count }`.

**`GigDto`** (agenda): `id, eventName, clientName, place, date, start (HH:mm), end (HH:mm), amount, quoteId`. Al aceptar una
cotización dirigida a un proveedor se puede crear el *gig* automáticamente.

**Estadísticas del proveedor y del propietario:** la app las calcula con `quotes` y `bookings`. Si se quieren
«visitas», usar `monthlyStats` (incrementar al ver el detalle) y exponer `GET /stats/me?months=6`.

### 2.13 Avisos (notificaciones) — ⏳

| Método y ruta | Rol | Respuesta |
|---|---|---|
| `GET /notices` | autenticado | `200 { data: [ { id, type, title, body, readAt, createdAt } ] }` |
| `POST /notices/read` (propuesto) | autenticado | `204`; marca todos como leídos |

- Se crean en el servidor: cotización respondida, reserva creada, mensaje nuevo, recordatorio. `kind` del esquema ↔ `type` de la app.
- Purga a los 90 días (`purgeAt`). El worker ya genera avisos con IDs deterministas (UUIDv5, commit `5edbbbf`).

### 2.14 Subir fotos — ⏳

`POST /uploads` (`multipart/form-data`: `file`, `purpose` = `venue_photo|floor_plan|provider_photo`) → `201 { url }`.

- JPG o PNG, máx. 5 MB; validar el **tipo real** del archivo (no solo la extensión); quitar metadatos EXIF.
- Bucket S3 **privado y propio** (no el de la landing) servido por CloudFront; la URL se guarda después con `PATCH`.
- Costo: dentro de la capa gratuita para el volumen de la demo; confirmar antes de crear recursos.

### 2.15 Asistente e ideas con IA — apagado por costo $0

| Método y ruta | Rol | Comportamiento hoy |
|---|---|---|
| `POST /assistant/messages` | client | **`503 Service Unavailable`** mientras `Assistant__Enabled=false` |
| `GET` · `DELETE /assistant/messages` (historial) | client | Disponibles, retención 30 días (`assistantMessages`) |
| `POST /ai/ideas` | client | **`503`** (misma regla) |

- Sin `modelId`, sin permiso `bedrock:InvokeModel`, sin llamadas ni cargos en AWS (decisión de Rafa).
- Para pruebas locales: proveedor simulado detrás de la misma interfaz.
- ⚠️ La app espera `404` o `501` para mostrar «todavía no está conectado»: pedir a Cesar que trate también el **`503`**.
- Activarlo en el futuro requiere aprobar presupuesto, modelo, región, límites diarios y permisos IAM.

### 2.16 Fuera del MVP (requieren spec antes de programar)

Cobro real con pasarela y tarjetas (`paymentCards`), cancelar y reprogramar con reembolso, compartir el evento con
colaboradores, verificación obligatoria de cuenta, formulario de contacto (`contactMessages`), tour 360°, aliados del salón.

---

## 3. Mapa pantalla → endpoints

### 3.1 Acceso (visitante)

| Pantalla | Acciones | Endpoints |
|---|---|---|
| Inicio de visitante | Ver salones cercanos, vista previa | `GET /venues` |
| Registro | Crear cuenta eligiendo rol | `POST /auth/register` |
| Iniciar sesión | Entrar | `POST /auth/login` |
| Recuperar contraseña | Pedir código, cambiar contraseña | `POST /auth/password/forgot`, `/reset` |

### 3.2 Cliente

| Pantalla | Acciones | Endpoints |
|---|---|---|
| Explorar · Recomendados | Filtrar, ver mapa/lista, ♥ | `GET /venues`, `GET/POST/DELETE /favorites`, `GET /notices` |
| Detalle del salón | Fotos, disponibilidad, servicios, cotizar, reservar, ♥, mensaje | `GET /venues/:id`, `GET /venues/:id/availability`, `GET /venues/:id/reviews`, `POST /conversations` |
| Opiniones del salón · Escribir reseña | Leer, calificar | `GET /venues/:id/reviews`, `POST /reviews` |
| Favoritos | Ver, quitar | `GET /favorites`, `DELETE /favorites/…` |
| Solicitar cotización · Mis cotizaciones · Detalle | Pedir, ver respuesta, aceptar/rechazar | `POST/GET /quotes`, `GET /quotes/:id`, `POST /quotes/:id/accept|reject` |
| Reservar · Comprobante · Mis reservaciones · Administrar | Reservar, ver folio, buscar | `POST /bookings`, `GET /bookings`, `GET /bookings/:id`, `GET /bookings/by-folio/:folio` |
| Mi Evento | Crear/editar evento, accesos | `GET/POST /events`, `GET/PATCH /events/:id` |
| Invitados · Invitación | CRUD invitados; compartir (sin API) | `…/events/:id/guests` |
| Pendientes · Recordatorios · Cronograma | CRUD pendientes; recordatorios calculados | `…/events/:id/tasks` |
| Presupuesto · Presupuesto IA · Pagos | Plan por categoría, pagos externos | `GET/PATCH /events/:id` (`budgetPlan`, `externalPayments`) |
| Proveedores · Detalle · Comparar | Catálogo, paquetes, cotizar | `GET /providers`, `GET /providers/:id`, `POST /quotes` (target provider) |
| IA Studio · Asistente IA | Mesas/personal (local); ideas y chat | `POST /ai/ideas`, `POST /assistant/messages` (503 hoy) |
| Mensajes · Conversación | Lista y chat | `/conversations…` |
| Notificaciones | Ver avisos | `GET /notices` |
| Perfil | Datos, editar, cerrar sesión, borrar cuenta | `GET/PATCH/DELETE /users/me`, `POST /auth/logout` |
| Ayuda | FAQ (local) y contacto por correo | — |

### 3.3 Propietario de salón

| Pantalla | Acciones | Endpoints |
|---|---|---|
| Inicio | Resumen de salones, solicitudes, próximas reservas | `GET /venues/mine`, `GET /quotes`, `GET /bookings` |
| Mis salones · Editar salón | Registrar, editar, fotos, publicar/despublicar, eliminar | `GET /venues/mine`, `POST /venues`, `PATCH /venues/:id`, `POST /venues/:id/publish`, `POST /venues/:id/unpublish`, `DELETE /venues/:id`, `POST /uploads` |
| Calendario | Ver reservadas, bloquear/desbloquear | `GET /venues/:id/availability`, `POST/DELETE …/blocks` |
| Precios · Montajes | Fin de semana, temporada, montajes, plano | `PATCH /venues/:id` |
| Solicitudes · Detalle | Responder con total, anticipo y nota | `GET /quotes`, `GET /quotes/:id`, `POST /quotes/:id/response` |
| Pagos | Anticipos de sus reservas | `GET /bookings` |
| Estadísticas | Solicitudes, reservas y conversión por mes | `GET /quotes`, `GET /bookings` (o `GET /stats/me`) |
| Reseñas | Leer y responder | `GET /venues/:id/reviews`, `POST /reviews/:id/reply` |
| Aliados | Proveedores recomendados | fuera del MVP (`venues.allies`) |
| Mensajes · Perfil · Notificaciones | Igual que el cliente | ídem |

### 3.4 Proveedor

| Pantalla | Acciones | Endpoints |
|---|---|---|
| Inicio | Resumen de solicitudes y agenda | `GET /providers/me`, `GET /quotes`, `GET /providers/me/gigs` |
| Mi servicio | Datos, paquetes, precio, publicar | `GET /providers/me`, `POST /providers`, `PATCH /providers/me` |
| Galería · Zonas | Fotos, zonas de cobertura | `PATCH /providers/me`, `POST /uploads` |
| Solicitudes · Detalle | Responder cotizaciones | `GET /quotes`, `POST /quotes/:id/response` |
| Agenda | Eventos contratados | `…/providers/me/gigs` |
| Reseñas · Estadísticas | Leer, responder; métricas | `GET /providers/:id/reviews`, `POST /reviews/:id/reply` |

---

## 4. Modelo de datos (MongoDB)

Las 23 colecciones ya tienen esquema en `VirGo-API/db/schema/`. Resumen con lo que toca a cada módulo y los
**cambios necesarios** detectados al comparar con la app:

| Colección | Campos clave | Índices | Cambio necesario |
|---|---|---|---|
| `users` | `name, email, passwordHash, role, phone, isVerified, failedLoginCount, lockoutEndsAt, unreadNotices, city, defaultGuests, providerId` | `email` (único) | — |
| `sessions` | `userId, tokenHash, expiresAt, purgeAt, device, revokedAt` | `tokenHash`, `userId`, TTL `purgeAt` | — |
| `devices` | `userId, token, platform, appVersion` | `token` (único), `userId + updatedAt` | Registrar token push; solo `android` |
| `passwordResets` | `userId, codeHash, expiresAt, attempts` | `userId` (único), TTL `expiresAt` | Agregar `purpose` (`reset|verify`) si se usa para verificar correo |
| `venues` | `ownerId, name, shortName, description, address, zone, location, capacity, price { base, unit, minHours, weekendPct, highSeasonPct, highSeasonMonths }, services[], photos[{ url, order }], setups, floorPlanUrl, categories, rating, verified, status, publishedAt, deletedAt` | `2dsphere + status`, `ownerId`, `status + zone + categories` | Guardar `price.*Pct`, `highSeasonMonths`, `setups`, `publishedAt` y `deletedAt`; baja lógica con `status=deleted` |
| `venueDates` | `venueId, date, kind (blocked|booked), reason, note, bookingId` | `venueId + date` (único) | Devolver `_id` como `id` en `availability` |
| `bookings` | `folio, clientId, clientName, eventId, quoteId, idempotencyKey, venue { venueId, name, photoUrl }, date, hours, total, deposit, status, payments[]` | `folio` (único), `clientId + date`, `clientId + idempotencyKey`, `venue.venueId + date` | — |
| `counters` | `_id` (p. ej. `booking-2026`), `next` | — | Usar para el folio |
| `quotes` | `clientId, clientName, target { type, id, name }, eventId, eventType, eventDate, guests, requestedServices, message, status, response { items, note, subtotal, tax, total, validUntil, answeredAt }` | `clientId + createdAt`, `target + status + createdAt` | Agregar `response.deposit`; aceptar `target.type = provider` |
| `events` | `ownerId, name, eventType, date, guests, budget, hours, venue, design, budgetPlan, invitation, reminders[], vendors[], externalPayments[], collaborators[]` | `ownerId + date`, `collaborators.userId + date` | Exponer `budgetPlan` y `externalPayments` en la API |
| `eventGuests` | `eventId, name, phone, companions, status, table` | `eventId + status` | — |
| `eventTasks` | `eventId, title, dueDate, done, suggested` | `eventId + dueDate` | — |
| `favorites` | `userId, targetType, targetId, name, photoUrl, rating, createdAt` | `userId + targetType + targetId` (único) | — |
| `conversations` | `clientId, target { type, id, name }, targetUserId, quoteId, lastMessage, lastAt` | `clientId + lastAt`, `targetUserId + lastAt`, `clientId + target` (único) | — |
| `messages` | `conversationId, senderId, text, sentAt, readAt` | `conversationId + sentAt` | — |
| `reviews` | *(sin propiedades en el esquema)* | `target + createdAt`, `target + authorId` (único) | **Completar el esquema** (ver §2.11) |
| `providers` | `userId, businessName, category, description, zones, packages[], gallery[], coverUrl, rating, status, pricing, responseTime` | `userId` (único), `status + category + businessName` | — |
| `gigs` | `providerId, eventName, clientName, place, date, start, end, amount, quoteId` | `providerId + date + start` | — |
| `notices` | `userId, kind, title, body, link, read, createdAt, purgeAt` | `userId + createdAt`, TTL `purgeAt` | La app lee `type` y `readAt`: mapear `kind → type` y `read → readAt` |
| `assistantMessages` | `userId, role, text, createdAt, purgeAt` | `userId + createdAt`, TTL `purgeAt` | — |
| `monthlyStats` | `targetType, targetId, month, visits, requests, bookings` | `target + month` (único) | Solo si se agrega `GET /stats/me` |
| `paymentCards` · `contactMessages` | — | — | Fuera del MVP |

**Relaciones principales:** `users 1–N venues` (owner) · `users 1–N devices` · `users 1–1 providers` · `venues 1–N venueDates` ·
`users(client) 1–N quotes N–1 (venue|provider)` · `quotes 1–0..1 bookings` · `users(client) 1–N events 1–N eventGuests/eventTasks` ·
`users 1–N favorites` · `conversations 1–N messages` · `(venue|provider) 1–N reviews` · `providers 1–N gigs`.

---

## 5. Decisiones pendientes (incluye lo que preguntó Rafa)

| # | Decisión | Recomendación |
|---|---|---|
| D1 | ¿Cómo enviar correos (código de recuperación y verificación)? | Para la demo: **SMTP de una cuenta de Gmail exclusiva** (no la de Play ni la del profesor) con **verificación en dos pasos y contraseña de aplicación**, guardada solo en SSM/Secrets. Si el remitente de **Amazon SES** ya está verificado, SES es mejor técnicamente (en *sandbox* hay que verificar cada correo destinatario). No usar Gmail API por complejidad (OAuth). |
| D2 | ¿Verificación de correo obligatoria para entrar? | **Opcional** por ahora; el endpoint funciona, pero no bloquea el login. La app aún no tiene esa pantalla. |
| D3 | ¿Al restablecer contraseña se cierran todas las sesiones? | **Sí**, revocar todas (`sessions.revokedAt`). |
| D4 | Código de recuperación | 6 dígitos, vigencia **15 min**, un solo uso, hash en BD, **5 intentos**, un pedido nuevo reemplaza al anterior, **máx. 3 envíos por hora**. |
| D5 | `reset` sin correo | Pedir `{ email, code, password }` (cambio en la app). |
| D6 | Anticipo de la reserva | Fijar el % (p. ej. 30 %) en configuración del servidor, no en la app. |
| D7 | Cotización: anticipo y vencimiento | Guardar `response.deposit`; vencer a los 7 días o en `validUntil`. |
| D8 | Moderación al publicar salones | MVP: publicar directo (`published`); `review` queda para después. |
| D9 | Asistente e ideas con IA | Apagados (`503`) con costo $0, como decidió Rafa. |
| D10 | Fotos | Bucket S3 propio; confirmar costo antes de crearlo. |

**Para la demo con 6 dispositivos:** definir la cuenta remitente, la lista de 6 correos de prueba y una cuenta de
prueba por rol en producción, y cargar **salones de ejemplo** (el catálogo hoy está vacío). Las contraseñas de esas
cuentas se comparten por un canal seguro, nunca en Git ni en el grupo.

---

## 6. Orden de implementación sugerido

| Paso | Qué | Quién | Destraba |
|---|---|---|---|
| 0 | Fusionar PR #39 y **desplegar `main`** | Rafa revisa, Esaú despliega | Casi todo el cliente y el propietario |
| 1 | `forgot`/`reset` con correo (D1–D5) y `PATCH /users/me` | Rafa | Recuperar contraseña, editar perfil |
| 2 | `id` en `availability`; guardar precios por temporada y montajes | Rafa | Calendario, Precios, Montajes |
| 3 | `budgetPlan` y `externalPayments` en eventos | Rafa | Presupuesto y Pagos |
| 4 | Proveedores (`/providers…`, `gigs`, cotizar a proveedor) | Rafa + Esaú (esquemas) | Rol proveedor completo |
| 5 | Favoritos, mensajes, reseñas (completar esquema), avisos | Rafa | Favoritos, Mensajes, Reseñas, Notificaciones |
| 6 | Subir fotos (S3) | Rafa + Esaú | Fotos de salones y galería |
| 7 | Asistente e ideas: solo `503` y historial | Rafa | Pantallas de IA con mensaje claro |

**Cada paso:** spec `NNN-…` aprobado → implementación → pruebas unitarias, de integración (Mongo real) y negativas
(texto de 1 500 caracteres da `400`, recurso de otra persona da `404`) → Semgrep/CodeQL en verde → PR con una
revisión → despliegue acordado. **Probar en local antes de desplegar**: la app de Play usa producción.

---

## 7. Ajustes que necesita la app (para Cesar)

1. `POST /auth/password/reset` debe enviar también `email`.
2. Tratar `503` del asistente y de ideas como «todavía no está disponible».
3. `VenueSetupsRequestDto` está vacío y `VenuePricingRequestDto` no manda `weekendPct`, `highSeasonPct` ni `highSeasonMonths`.
4. `CreateReviewDto` debe incluir `targetType`.
5. `NoticeDto` espera `type` y `readAt`; acordar con el backend el nombre (el esquema usa `kind` y `read`).
6. **Recuperar contraseña** genera el código en el teléfono (`demoCode`): debe llamar a `/auth/password/forgot` y `/reset`.
7. Subir `versionCode` antes del siguiente release (el PR #54 sigue en `2 / 0.2.0`).


---

# Parte III · Matriz de trazabilidad

Pantalla → acción → endpoint → colección → estado del backend (✅ producción · 🟡 `main` sin desplegar · 🔵 PR #39 · ⏳ por construir).

| Pantalla | Acción | Endpoint | Colecciones | Estado |
|---|---|---|---|---|
| Crear cuenta | Registrar | `POST /auth/register` | `users` | ✅ (rol owner/provider 🟡) |
| Iniciar sesión | Entrar | `POST /auth/login` | `users`, `sessions` | ✅ |
| Perfil | Cerrar sesión | `POST /auth/logout` | `sessions` | ✅ |
| Recuperar contraseña | Pedir código | `POST /auth/password/forgot` | `users`, `passwordResets` | ⏳ |
| Recuperar contraseña | Cambiar contraseña | `POST /auth/password/reset` | `passwordResets`, `users`, `sessions` | ⏳ |
| Perfil | Ver datos | `GET /users/me` | `users` | ✅ |
| Perfil | Editar datos | `PATCH /users/me` | `users` | ⏳ |
| Perfil | Borrar cuenta | `DELETE /users/me` | `users`, `sessions` y datos del usuario | ✅ |
| Inicio de visitante · Explorar | Ver catálogo | `GET /venues` | `venues` | ✅ |
| Detalle del salón | Ver detalle | `GET /venues/:id` | `venues` | 🟡 |
| Detalle del salón · Calendario | Ver disponibilidad | `GET /venues/:id/availability` | `venueDates`, `bookings` | 🟡 (falta `id`) |
| Calendario | Bloquear día | `POST /venues/:id/blocks` | `venueDates` | 🟡 |
| Calendario | Desbloquear día | `DELETE /venues/:id/blocks/:blockId` | `venueDates` | 🟡 |
| Inicio, Mis salones, Precios, Montajes | Ver mis salones | `GET /venues/mine` | `venues` | 🟡 |
| Editar salón | Crear borrador | `POST /venues` | `venues` | 🟡 |
| Editar salón · Precios · Montajes | Guardar cambios | `PATCH /venues/:id` | `venues` | 🟡 (no guarda % ni montajes) |
| Mis salones | Publicar | `POST /venues/:id/publish` | `venues` | 🟡 |
| Solicitar cotización · Proveedores | Pedir cotización | `POST /quotes` | `quotes`, `notices` | ✅ (proveedor ⏳) |
| Mis cotizaciones · Solicitudes · Inicio · Estadísticas | Listar | `GET /quotes` | `quotes` | 🔵 |
| Detalle de cotización · Detalle de solicitud | Ver | `GET /quotes/:id` | `quotes` | 🔵 |
| Detalle de solicitud | Responder | `POST /quotes/:id/response` | `quotes`, `notices` | 🔵 (falta `deposit`) |
| Detalle de cotización | Aceptar / rechazar | `POST /quotes/:id/accept|reject` | `quotes` | 🔵 |
| (worker) | Vencer | `POST /quotes/:id/expire` | `quotes` | 🔵 |
| Reservar | Reservar | `POST /bookings` | `bookings`, `counters`, `venueDates`, `quotes`, `notices` | ✅ |
| Mis reservaciones · Inicio · Calendario · Pagos (propietario) | Listar | `GET /bookings` | `bookings` | 🔵 |
| Comprobante · Administrar | Ver | `GET /bookings/:id` | `bookings` | 🔵 |
| Mis reservaciones | Buscar por folio | `GET /bookings/by-folio/:folio` | `bookings` | 🔵 |
| Mi Evento | Listar / crear | `GET/POST /events` | `events` | 🔵 |
| Mi Evento · IA Studio | Ver / editar | `GET/PATCH /events/:id` | `events` | 🔵 |
| Presupuesto · Presupuesto IA · Pagos | Guardar plan y pagos | `PATCH /events/:id` (`budgetPlan`, `externalPayments`) | `events` | ⏳ |
| Invitados | Listar / agregar / editar / borrar | `…/events/:id/guests…` | `eventGuests` | 🔵 |
| Pendientes · Recordatorios · Cronograma | Listar / agregar / editar / borrar | `…/events/:id/tasks…` | `eventTasks` | 🔵 |
| Explorar · Favoritos · Detalle | Listar / agregar / quitar | `GET/POST/DELETE /favorites…` | `favorites` | ⏳ |
| Mensajes · Conversación · Detalle del salón | Listar / iniciar / leer / enviar | `/conversations…` | `conversations`, `messages`, `notices` | ⏳ |
| Opiniones · Reseñas (propietario y proveedor) | Ver | `GET /venues/:id/reviews`, `GET /providers/:id/reviews` | `reviews` | ⏳ |
| Escribir reseña | Calificar | `POST /reviews` | `reviews`, `venues`/`providers` (rating) | ⏳ |
| Reseñas (propietario y proveedor) | Responder | `POST /reviews/:id/reply` | `reviews` | ⏳ |
| Proveedores · Comparar | Catálogo | `GET /providers` | `providers` | ⏳ |
| Detalle del proveedor | Ver | `GET /providers/:id` | `providers` | ⏳ |
| Mi servicio · Galería · Zonas · Inicio | Ver / crear / editar | `GET/PATCH /providers/me`, `POST /providers` | `providers`, `users` | ⏳ |
| Agenda | Listar / agregar / editar | `…/providers/me/gigs…` | `gigs` | ⏳ |
| Explorar · Notificaciones | Ver avisos | `GET /notices` | `notices` | ⏳ |
| Editar salón · Galería | Subir foto | `POST /uploads` | S3 + `venues`/`providers` | ⏳ |
| IA Studio | Ideas | `POST /ai/ideas` | — | ⏳ apagado (`503`) |
| Asistente IA | Preguntar | `POST /assistant/messages` | `assistantMessages` | ⏳ apagado (`503`) |
| Invitación · Compartir · Ayuda · Mesas y personal | (local) | — | — | No requiere API |
