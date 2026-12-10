# Memoria — VirGo API (Backend)

Bitácora oficial del proyecto (Art. X de [`constitution.md`](constitution.md)). Cada sesión de trabajo agrega una entrada al final de la sección «Bitácora» con la skill [`registrar-memoria`](.opencode/skills/registrar-memoria/SKILL.md).

## Estado actual

| Campo | Valor |
|---|---|
| Constitución | v1.2.0 ratificada el 2026-11-04 |
| Módulo en curso | Vertical slice local de `003`–`009`; validación cloud y despliegue pendientes |
| Tareas | Implementación local: 7 endpoints, 23 pruebas automatizadas aprobadas |
| URL de producción | Pendiente (se obtiene en `002`: T209) |
| Costo acumulado en AWS | $0 USD (todavía no se crea ningún recurso) |
| Siguiente paso | Cerrar el merge, actualizar el PR #5 y preparar validación IaC/cloud sin crear recursos aún |

## Módulos

| Módulo | Estado | Notas |
|---|---|---|
| `000-arquitectura-base` | 📝 En revisión | Base técnica sin funcionalidad del negocio; infraestructura y CI/CD se movieron a `001` y `002` |
| `001-infraestructura-iac` | ✏️ Borrador | 12 servicios de AWS, HTTPS, $0, Checkov |
| `002-pipeline-cicd` | ✏️ Borrador | Ruleset, CI con 5 tipos de prueba y DevSecOps, CD manual, humo |
| `003-auth-login` | ✏️ Borrador | `POST /api/v1/auth/login`; espera a `000`–`002` |
| `004-auth-logout` | ✏️ Borrador | `POST /api/v1/auth/logout`; espera a `003` |
| `011`–`097` | ✏️ Borrador | 87 specs, uno por endpoint; ver `docs/backend/ENDPOINTS.md` |
| `900-infraestructura-iac`, `901-pipeline-cicd` | ✏️ Borrador | Antes `001` y `002`; van al final, como pidió el profesor |
| `010-contrato-datos` | ✏️ Borrador | Antes `007-esquema-mongodb`; alinea la API con `VirGo-Database` |
| `005-auth-registro`, `006-auth-renovar-sesion` | 💡 Propuestos | Salieron del alcance de `003` y `004` |

## Decisiones (ADR)

| ADR | Fecha | Decisión | Motivo |
|---|---|---|---|
| ADR-00 | 2026-10-29 | Backend en **.NET 10** (ASP.NET Core Web API) | Mismo stack que el proyecto de referencia del curso |
| ADR-01 | 2026-10-29 | **Lambda + API Gateway HTTP API** en lugar de EC2 + ALB | HTTPS sin dominio y costo $0; el ALB cobra por hora |
| ADR-02 | 2026-10-29 | Runtime `dotnet10` administrado o `provided.al2023` *self-contained* | Se decide en T020 tras verificar la disponibilidad |
| ADR-03 | 2026-10-29 | ~~DynamoDB provisionado~~ **Reemplazada por ADR-23** | — |
| ADR-04 | 2026-10-29 | **Persistencia en memoria** para local y pruebas | Arranque en local con un solo comando |
| ADR-05 | 2026-10-29 | **OIDC** GitHub → AWS | Sin llaves de acceso de larga duración |
| ADR-06 | 2026-10-29 | **AWS SAM** como infraestructura como código | Nativo para Lambda y API Gateway; `sam delete` borra todo |
| ADR-07 | 2026-10-29 | Secretos en **SSM Parameter Store** | Gratis; Secrets Manager cuesta $0.40 por secreto al mes |
| ADR-08 | 2026-10-29 | Prefijo fijo `/api/v1` | Simplicidad mientras solo exista la v1 |
| ADR-09 | 2026-11-03 | **CD manual** (`workflow_dispatch`, *environment* `production`) | Indicación del curso (clase del 29/10) |
| ADR-10 | 2026-11-03 | **Ruleset** de GitHub en lugar de la protección de rama clásica | Mecanismo actual; exportable a JSON |
| ADR-11 | 2026-11-03 | **Índice TTL de MongoDB** para las sesiones | Limpieza gratis |
| ADR-12 | 2026-11-03 | **Checkov** para la IaC | Revisa seguridad, no solo sintaxis |
| ADR-13 | 2026-11-03 | **SNS + CloudWatch Alarms** | Alarmas de 5xx y *throttling* gratis |
| ADR-14 | 2026-11-03 | **Stryker.NET** para mutación, primero en modo reporte | Mide la calidad de las pruebas; umbral tras medir |
| ADR-15 | 2026-11-03 | **Gitleaks + dependency review** | Funcionan sin GitHub Advanced Security |
| ADR-16 | 2026-11-03 | Proyecto **`VirGo.SecurityTests`** | Check independiente para seguridad |
| ADR-17 | 2026-11-03 | `PasswordHasher<T>` de Identity (PBKDF2) | Incluido en el SDK, sin dependencias nativas |
| ADR-18 | 2026-11-03 | JWT de 15 min + token de sesión opaco de 30 días con huella y `sid` | Tokens cortos y sesiones revocables |
| ADR-19 | 2026-11-03 | Bloqueo por cuenta guardado en la tabla | En Lambda la memoria no se comparte |
| ADR-20 | 2026-11-03 | Validar `sid` contra la tabla en cada ruta protegida | Logout efectivo en todas las instancias |
| ADR-21 | 2026-11-03 | Logout sin cuerpo; la sesión sale del `sid` | Menos datos sensibles en tránsito |
| ADR-22 | 2026-11-03 | MCP permitidos: `aws-docs`, `mongodb` (solo lectura) y `github` | La base es MongoDB, como en la clase |
| ADR-23 | 2026-11-03 | **MongoDB Atlas M0** en AWS `us-east-1` como base de datos | Decisión del equipo: la base se hace en MongoDB; M0 es gratis permanente |
| ADR-24 | 2026-11-03 | Atlas con lista de acceso `0.0.0.0/0` y controles compensatorios | Lambda no tiene IP fija sin NAT (prohibido); M0 no admite *private endpoint* |
| ADR-25 | 2026-11-03 | **Testcontainers** para probar los repositorios de MongoDB en el CI | Gratis en GitHub Actions; local sigue sin Docker (en memoria) |
| ADR-26 | 2026-11-03 | **Repositorio único** `virgorent/VirGO_Backend` con carpetas por proyecto; `.github/` en la raíz | Decisión del equipo |
| ADR-27 | 2026-11-04 | ~~`db/schema/` como fuente de verdad~~ **Modificada por ADR-32:** es copia generada | `VirGo-Database` ya coincide con la base |
| ADR-28 | 2026-11-04 | `_id` y referencias como **texto UUID** | Lo confirma `VirGo-Database` |
| ADR-29 | 2026-11-04 | `monthlyStats._id` determinista | Permite el `upsert` con `$inc` |
| ADR-30 | 2026-11-04 | **Semgrep, SonarCloud y OWASP ZAP** en cada PR | Clase del 2026-11-04 y proyecto de referencia |
| ADR-31 | 2026-11-04 | **Mutación nocturna**, fuera de los checks requeridos | Mantiene el CI corto, como la referencia |
| ADR-32 | 2026-11-05 | **`VirGo-Database/src/catalog/` es la fuente de verdad**; `db/schema/` se genera desde el catálogo y la API no ejecuta DDL | Evita divergencia y ediciones manuales; detalle verificado el 2026-11-07 |
| ADR-33 | 2026-11-05 | Testcontainers con los validadores reales | La persistencia en memoria no detecta rechazos |

## Cambios de contrato (compartidos con Móvil)

| Fecha | Cambio | Aviso a Móvil |
|---|---|---|
| 2026-10-29 | Contrato base definido: `/api/v1`, Problem Details, `camelCase`, UTC, JWT Bearer, `GET /health`, `GET /openapi/v1.json` | ✅ Registrado también en `VirGo-Movil/memoria.md` |
| 2026-11-03 | **Propuesto:** `POST /api/v1/auth/login` (JSON en `specs/003-auth-login/plan.md` §6.1) y `POST /api/v1/auth/logout` (`specs/004-auth-logout/plan.md` §6.1). Se confirma al desplegar | ✅ Registrado como propuesto en `VirGo-Movil/memoria.md` |

## Costos y recursos en la nube

| Fecha | Recurso | Acción | Costo estimado |
|---|---|---|---|
| — | — | Aún no se crean recursos | $0 |
| (planeado) | MongoDB Atlas M0 `virgo-cluster` | Se crea en `001`: T101, sin método de pago | $0 |

---

## Bitácora

### 2026-10-29 · Análisis del proyecto de referencia

- **Autor:** equipo + Claude Code
- **Módulo / tareas:** — (preparación)
- **Qué se hizo:**
  - Se revisó el repositorio de referencia del profesor (`edelomeza/WebAPIDevSecOpsScalling`): .NET 10 Web API, `AGENTS.md`, archivos `Memoria*.md`, GitHub Actions y AWS EC2 + ALB con CloudFormation.
  - Se identificó que el ALB genera costo (alrededor de $7–10 USD cada 2 semanas), lo que contradice el requisito de costo cero.
- **Evidencia:** `MemoriaAWS.md` del repositorio de referencia, sección «Cálculo 14 días».
- **Decisiones:** ADR-00 y ADR-01 (mantener .NET y cambiar a serverless).
- **Costo:** $0, sin cambios.
- **Pendiente:** crear los archivos SDD.

### 2026-10-29 · Archivos de gobernanza y specs de la arquitectura base

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** `specs/000-arquitectura-base` · ninguna ejecutada
- **Qué se hizo:**
  - Se crearon `constitution.md` v1.0.0, `AGENTS.md` y esta `memoria.md`.
  - Se crearon 5 subagentes en `.opencode/agents/`: `arquitecto`, `dev-dotnet`, `qa`, `seguridad` y `devops-aws`.
  - Se crearon 4 skills internas en `.opencode/skills/`: `sdd-flujo`, `registrar-memoria`, `verificar-constitucion` y `desplegar-aws`, más la lista filtrada de skills externas en `AGENTS.md`.
  - Se redactaron `spec.md` (8 historias técnicas, 15 RF, 7 RNF y 10 CA), `plan.md` (Constitution Check, 8 ADR, diseño y costo de $0) y `task.md` (35 tareas en 8 fases, con matriz de trazabilidad).
- **Evidencia:** archivos en el repositorio. El Constitution Check del plan tiene los 12 artículos en ✅.
- **Decisiones:** ADR-02 a ADR-08.
- **Costo:** $0, sin recursos creados.
- **Pendiente:**
  - Revisión del profesor y del equipo.
  - Responder las preguntas abiertas P-01 (correo del presupuesto) y P-02 (quién aprueba los PR).
  - Al aprobarse, empezar por T001. **No se ejecutan tareas hasta la aprobación.**

### 2026-11-03 · Lineamientos de clase: specs atómicos, check.md, DevSecOps, CD manual y MCP

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** gobernanza · `specs/000`–`004` · ninguna tarea ejecutada
- **Qué se hizo:**
  - Se revisaron las grabaciones de clase del 28 y 29 de octubre y se aplicaron sus lineamientos.
  - Se propuso la enmienda **v1.1.0** de `constitution.md`: `check.md` y specs atómicos, redacción anticipada de specs funcionales, `.gitignore` y escaneos DevSecOps, cinco tipos de prueba con mutación, servicios auxiliares de AWS, ruleset, **CD manual**, aprendizaje tras el despliegue, MCP y README en inglés.
  - Se crearon `README.md` (inglés), `.gitignore` DevSecOps y `opencode.json` (MCP `aws-docs`, `dynamodb`, `github`).
  - La infraestructura y el CI/CD de `000` se separaron en `001-infraestructura-iac` y `002-pipeline-cicd`; `000` conserva el contexto global y la tabla de equivalencias de tareas.
  - Se redactaron `003-auth-login` y `004-auth-logout` con su JSON de contrato para Móvil.
  - Se agregó `check.md` a `000`–`004` y se actualizaron `AGENTS.md`, los 5 subagentes y las skills `sdd-flujo`, `verificar-constitucion`, `desplegar-aws` y `registrar-memoria`.
- **Evidencia:** archivos en el repositorio.
- **Decisiones:** ADR-09 a ADR-22.
- **Costo:** $0, sin recursos creados.
- **Aprendizaje:** el ejemplo de clase usa MongoDB; se mantuvo DynamoDB por costo cero y se eligió su MCP equivalente.
- **Pendiente:**
  - Aprobar la enmienda v1.1.0 (la aprueba el equipo, Art. XI.2).
  - Responder: `001` P-01 (correo de alertas) y P-02 (vigencia de créditos), `002` P-01 (quién aprueba PR) y P-02 (repositorio público o privado), `003` P-01 (bloqueo) y P-02 (agregar `intentos_fallidos` y `bloqueado_hasta` al modelo de datos).
  - Fijar las versiones de los MCP al instalarlos (`001`: T100, `002`: T200).

### 2026-11-03 · Cambio de base de datos: DynamoDB → MongoDB Atlas M0

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** gobernanza · `specs/000`–`004` · ninguna tarea ejecutada
- **Qué se hizo:**
  - Por decisión del equipo, la base de datos será **MongoDB** (ADR-23 reemplaza a ADR-03).
  - Se ajustó la propuesta de enmienda v1.1.0: Art. III.4 (MongoDB e índices creados por la app), V.11 (seguridad de Atlas) y VII (Atlas M0 como única excepción externa, sin método de pago).
  - `000`: proveedor `MongoDb`, `MongoClient` único e inicializador de índices (T019). `001`: nueva T101 para crear el clúster M0, los usuarios y el acceso; la antigua T020 pasa a ser T110; la cadena de conexión va a SSM. `003` y `004`: colecciones `users` y `sessions`, índices (único en `email`, TTL en `purgeAt`) y pruebas con Testcontainers.
  - MCP: `dynamodb` → `mongodb` (`mongodb-mcp-server`, solo lectura).
- **Decisiones:** ADR-23, ADR-24 y ADR-25; ADR-11 pasa a índice TTL de MongoDB.
- **Costo:** $0.
- **Aprendizaje:** el aislamiento de red de Atlas (*private endpoint*, IP fija) requiere servicios de pago; se documentaron controles compensatorios.
  - `Modelo de datos VirGo.md` pasó al borrador 3 para MongoDB: 22 colecciones con sus índices (únicos, TTL y `2dsphere`), `$jsonSchema` y transacciones en lugar de la tabla única de DynamoDB.
- **Pendiente:** `001` P-03 (dueño de la organización de Atlas); `003` P-02 (confirmar `failedLoginCount` y `lockoutEndsAt` en `users`).

### 2026-11-03 · Repositorio único `Karasu0001/virGO_App`

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** gobernanza · `specs/000`, `001`, `002` · ninguna tarea ejecutada
- **Qué se hizo:**
  - El equipo usará un solo repositorio con carpetas `VirGo-API/` y `VirGo-Movil/` en `main`. La base SDD de Cesar Augusto (raíz, `nv-00` y `nv-01`) queda como gobernanza global y esta constitución se subordina a ella en los principios generales.
  - `.github/` pasa a la raíz; workflows con prefijo `api-`, `security.yml` común, ruleset único y job `changes` en lugar de filtros `paths`.
  - El rol OIDC queda limitado a `Karasu0001/virGO_App`.
- **Evidencia:** PR desde la rama `docs/sdd-virgo`.
- **Decisiones:** ADR-26.
- **Costo:** $0.
- **Aprendizaje:** un check requerido omitido por `paths` deja el PR pendiente; en repositorio único hay que usar jobs condicionales.
- **Pendiente:** `002` P-02 (el repositorio parece privado y el ruleset no aplicaría) y P-03 (uso de `rama-apis`); `.specify/` lo exige la constitución global, pero no existe en el repositorio.

### 2026-11-04 · El repositorio pasa a la organización `virgorent`

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** gobernanza · `specs/000`, `001`, `002` · ninguna tarea ejecutada
- **Qué se hizo:** no se pudo transferir `Karasu0001/virGO_App`, así que se creó `virgorent/VirGO_Backend` vacío y se subieron `main`, `rama-apis`, `rama-backend`, `rama-movil` y `docs/sdd-virgo` con su historial. Las referencias vigentes, incluido el `sub` de OIDC, apuntan al repositorio nuevo; las entradas anteriores de esta bitácora conservan el nombre de entonces.
- **Evidencia:** `git ls-remote` muestra los mismos commits en ambos repositorios.
- **Decisiones:** `virgorent/VirGO_Backend` es el repositorio oficial.
- **Costo:** $0.
- **Aprendizaje:** ninguno.
- **Pendiente:** archivar `Karasu0001/virGO_App` cuando el equipo confirme; `002` P-02 (el repositorio es privado y el ruleset no aplicaría).

### 2026-11-04 · El repositorio ya es público

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** gobernanza · ninguna tarea ejecutada
- **Qué se hizo:** se comprobó que `virgorent/VirGO_Backend` es público, con lo que el ruleset y los revisores de los *environments* ya están disponibles en el plan Free. Se corrigió el conteo de tareas de `001` (11, por la T101 de Atlas).
- **Evidencia:** la API pública de GitHub responde `visibility: public`. `Karasu0001/virGO_App` responde «not found».
- **Decisiones:** se resuelve `VirGo-API` `002` P-02.
- **Costo:** $0.
- **Aprendizaje:** al ser público, todo lo que se suba es visible; Gitleaks y la protección de push son prioritarios.
- **Pendiente:** crear el ruleset (`002`: T207) y aclarar `002` P-03 (`rama-apis`).

### 2026-11-04 · Saneamiento tras la clase: esquema, pipeline y validaciones

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** `007`: T702 y T703 · `000`, `002`, `003`, `004` actualizados
- **Qué se hizo:**
  - Se revisó `virgo_dev` en modo lectura: 22 colecciones y 59 índices, pero contradecía al modelo, y 0 de 77 campos de texto libre tenían `maxLength`.
  - Se creó `db/schema/` y `db/tools/check_schema.py`, con correcciones y longitudes. **Todavía no se aplica a la base** (T704).
  - `002` suma Semgrep, SonarCloud, OWASP ZAP, comentario de calidad en el PR y mutación nocturna: 13 herramientas.
  - Se agregó la regla «ningún campo sin límite» (Art. VI.6, RF-16, T036).
  - Se crearon la plantilla de PR, `CHECKLIST_PR.md`, Dependabot, el ruleset exportado, `.editorconfig`, `Directory.Build.props`, `appsettings.Example.json` y `.specify/templates/`.
  - Se comprobó que existen los paquetes de los MCP y se fijaron sus versiones: `mongodb-mcp-server@3.2.2 --readOnly` y `awslabs.aws-documentation-mcp-server@1.2.4`. Falta instalarlos y probarlos (T100).
- **Evidencia:** `check_schema.py`: 0 diferencias sin credenciales; `--live`: 25 diferencias, pendientes de T704.
- **Decisiones:** ADR-27 a ADR-31.
- **Costo:** $0.
- **Aprendizaje (5 porqués):** la causa raíz fue que nada comparaba los documentos con la realidad; `verificar-constitucion` ahora lo exige.
- **Pendiente:** `007` P-01 a P-05 (T701), T700 y T704; D5 (Redis y colas) y D6 (Pact y pruebas de base de datos) con el profesor; revisión de otra persona antes de aprobar v1.1.0.

### 2026-11-05 · Contrato de datos con VirGo-Database

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** `010-contrato-datos` · `VirGo-Database` `000` y `001` · ninguna tarea de código
- **Qué se hizo:**
  - Se compararon en modo lectura la base, el catálogo de `VirGo-Database` y `db/schema/`: el catálogo coincide 22 de 22 con `virgo_dev`, y `db/schema/` difiere en 8 colecciones.
  - `007-esquema-mongodb` pasó a `010-contrato-datos`, porque el PR #5 usa `007-venues-catalog`.
  - Se redactaron los specs `000-base-datos` y `001-contrato-con-api` de `VirGo-Database`.
- **Evidencia:** `check_schema.py --live`: 25 diferencias; comparación del catálogo: 22 de 22.
- **Decisiones:** ADR-32 y ADR-33; ADR-27 modificada.
- **Costo:** $0.
- **Aprendizaje:** dos personas definieron el esquema por separado; la comparación contra la base lo reveló.
- **Pendiente:** decidir `VirGo-Database` `001` P-01, P-02 y P-05, y aplicarlo antes de desplegar el PR #5.

### 2026-11-05 · Correcciones de la evaluación: bloques de specs

- **Autor:** equipo + Claude Code (`arquitecto`)
- **Módulo / tareas:** `011`–`097`, `900`, `901` · ninguna tarea de código
- **Qué se hizo:**
  - El profesor pidió el orden: gobernanza, arquitectura base, todos los endpoints, infraestructura y pipeline.
  - Se inventariaron 94 endpoints, sin duplicados, y se redactó un spec por endpoint a partir de `API-HANDOFF.md` §9, el catálogo y el checklist.
  - `001` y `002` pasaron a `900` y `901`, y se agregó el listado de servicios adaptado a costo cero.
- **Evidencia:** `docs/backend/` y `docs/frontend/`.
- **Decisiones:** un spec por endpoint (Art. I.5); backend y frontend se documentan por separado. Las tareas de `900` y `901` conservan sus IDs.
- **Costo:** $0.
- **Aprendizaje:** los specs se generaron desde datos estructurados; requieren revisión humana antes de aprobarse.
- **Pendiente:** resolver las preguntas abiertas de cada spec y los 10 endpoints que requieren decisión; conseguir la URL.
### 2026-11-05 · Vertical slice y alineación con el esquema versionado

- **Autor:** equipo + OpenCode (`dev-dotnet`)
- **Módulo / tareas:** `003`–`009` · PR #5
- **Qué se hizo:**
  - Se implementaron siete endpoints de autenticación, perfil, catálogo, cotizaciones y reservaciones con persistencia en memoria y MongoDB.
  - Se incorporó `db/schema/` desde `main` como contrato versionado y se ajustaron `users`, `quotes` y `bookings` para respetar campos requeridos y propiedades opcionales.
  - Se resolvió el merge de `origin/main` en la rama `feat/vertical-slice-7-apis` y se publicó el resultado en el PR #5.
- **Evidencia:** `dotnet build VirGo.slnx -c Release --no-restore -warnaserror` sin advertencias; `dotnet test VirGo.slnx -c Release`: 28 pruebas aprobadas (2 unitarias, 23 integración, 3 seguridad).
- **Costo:** $0; no se crearon recursos AWS ni Atlas.
- **Pendiente:** ejecutar `db/tools/check_schema.py` cuando Python esté disponible; completar la validacion live contra Atlas y el despliegue autorizado.

### 2026-11-05 · Revisión del PR y corrección de bloqueos

- **Autor:** equipo + OpenCode (`qa`, `seguridad`)
- **Módulo / tareas:** `003`, `009`, `002` · PR #5
- **Qué se corrigió:**
  - Se implementó idempotencia persistida para reservaciones mediante `idempotencyKey` y un índice único por cliente.
  - Se agregó bloqueo de cuenta tras cinco fallos consecutivos, con respuesta 429 y `Retry-After` en el siguiente intento.
  - Se alinearon validaciones de entrada con los límites de `db/schema/`, se eliminó la clave JWT de `appsettings.json` y se corrigió la validación de sesión/correlación señalada por CodeQL.
  - Se corrigieron CloudFormation, CORS, la ruta del template generado en el despliegue y los gates de esquema/dependencias del CI.
- **Evidencia local:** build estricto sin advertencias; 19 pruebas de integración, 2 unitarias y 3 de seguridad aprobadas.
- **Pendiente:** confirmar los nuevos checks remotos de CodeQL, IaC, esquema y seguridad; no hacer merge sin aprobación humana.

### 2026-11-05 · Correcciones de contrato y pruebas del vertical slice

- **Autor:** equipo + OpenCode (`dev-dotnet`, `qa`)
- **Módulo / tareas:** `005`–`009` · PR #5
- **Qué se corrigió:**
  - Se rechazaron elementos nulos en servicios de cotizacion y se diferenciaron errores `400` de venues inexistentes `404`.
  - El catalogo local usa categorias y amenities permitidos por `db/schema/venues.json`.
  - Las reservaciones respetan `price.unit` y `minHours`, calculan el anticipo por defecto al 30% y rechazan importes fuera de rango.
  - Se agregaron pruebas de validacion, autenticacion, filtros, fecha, venue inexistente, payload nulo, importe invalido y concurrencia de idempotencia.
  - Se versiono `API-HANDOFF.md` como snapshot auditable del contrato citado por los specs.
- **Evidencia:** `dotnet test VirGo.slnx -c Release`: 35 pruebas aprobadas (30 integracion, 2 unitarias, 3 seguridad); CI remoto previo verde para build, esquema, IaC, mutacion, CodeQL, Gitleaks y dependency review.
- **Costo:** $0; no se crearon recursos AWS ni Atlas.
- **Pendiente:** persistencia live contra Atlas, prueba de humo HTTPS, OIDC y aprobacion humana del PR; no hacer merge automaticamente.

### 2026-11-06 · Caché distribuida con Redis

- **Autor:** equipo + Claude Code (`dev-dotnet`)
- **Módulo / tareas:** `098-cache-redis` · T9801 y T9802
- **Qué se hizo:** caché *cache-aside* del catálogo de salones sobre `IDistributedCache`, con fallo abierto y caché en memoria si no hay Redis configurado.
- **Evidencia:** `dotnet test`: 43 de 43 (10 unitarias, 30 de integración y 3 de seguridad).
- **Decisiones:** ADR-34 a ADR-36.
- **Costo:** $0; no se creó ningún recurso.
- **Aprendizaje:** ElastiCache no encaja con costo cero ni con Lambda fuera de una VPC.
- **Pendiente:** aprobar el proveedor (Art. VII), crear Redis, conectarlo y probar con Redis real.

### 2026-11-06 · Estructura alineada con el proyecto de referencia

- **Autor:** equipo + Claude Code (`dev-dotnet`, `qa`, `devops-aws`)
- **Módulo / tareas:** `000`, `002` y `098`
- **Qué se hizo:**
  - Capas: DTOs en `VirGo.Api/Dto` y pruebas de arquitectura de todas las capas.
  - Pruebas: `VirGo.ContractTests`, `VirGo.DatabaseTests` y `VirGo.PerformanceTests`, y más pruebas de seguridad.
  - Pipeline: pruebas por tipo, Semgrep, SonarCloud, OWASP ZAP, *hardening report*, *quality gate* y mutación nocturna.
  - Se corrigió la inestabilidad de las pruebas por el límite de solicitudes.
  - Se agregaron `docs/RAMAS.md`, `memorias/` y una memoria por proyecto de pruebas.
- **Evidencia:** `dotnet test`: 174 de 174. Los workflows no se han ejecutado en GitHub.
- **Costo:** $0.
- **Aprendizaje:** el 35 de 35 anterior salió de una corrida en frío; en corridas rápidas fallaban 11 pruebas. Hay que repetir las suites.
- **Pendiente:** ejecutar el CI en GitHub, configurar SonarCloud y aprobar la estrategia de ramas.

### 2026-11-11 · Primer despliegue en AWS

- **Autor:** Angelica + Claude Code (`devops-aws`)
- **Módulo / tareas:** `900` (T107, T108), `901` (T209)
- **Qué se hizo:** cuenta AWS propia en plan Free, presupuesto de $1, secretos en SSM y `sam deploy` del stack `virgo-api-prod`.
- **Correcciones:** secretos leídos de SSM al arrancar, sin concurrencia reservada, sin KMS propio, alarma con la métrica `5xx` y `NextFolioAsync` sin `SetOnInsert`.
- **Evidencia:** <https://rcof55a3c9.execute-api.us-east-1.amazonaws.com/health> responde 200; `/api/v1/venues` responde 200 conectado a Atlas.
- **Costo:** $0.
- **Pendiente:** usuario `virgo-api-prod` en Atlas, catálogo y datos en la base `virgo`, y despliegue por OIDC.

### 2026-11-11 · Correcciones posteriores al despliegue

- **Autor:** Rafael + OpenCode (`dev-dotnet`, `qa`, `seguridad`)
- **Módulo / tareas:** `003`–`009`, `900`
- **Qué se corrigió:** cotizaciones y reservaciones ahora exigen el rol `client`; un bloqueo de login expirado reinicia `failedLoginCount` antes del siguiente intento; CORS quedó alineado entre `appsettings.json` y `infra/template.yaml` con `http://localhost:3000`.
- **Evidencia:** `sam validate --template-file infra/template.yaml --lint` aprobado; CodeQL remoto sin alertas activas. La compilación local de la worktree de seguimiento quedó pendiente por falta de resolución DNS hacia NuGet.
- **Pendiente:** publicar una nueva rama/PR porque PR #5 y el PR de despliegue ya están fusionados; no desplegar desde esta cuenta.

### 2026-11-11 · Servicios de AWS nuevos: colas, observabilidad, correo, medios y tareas programadas

- **Autor:** Angelica + Claude Code (`dev-dotnet`, `devops-aws`)
- **Módulo / tareas:** `099` (T9901–T9906), `902` (T90201–T90203), `903` (T90301–T90303), `904` (T90401–T90402), `905` (T90501–T90503), `900` 1.1.0 (T111); `906` solo redactado
- **Qué se hizo:**
  - Constitución v1.3.0 (**propuesta**): servicios nuevos en el Art. VII, regla VII.6 para servicios sin capa gratuita permanente y rastreo y tablero en IX.4 y IX.5.
  - Cola `virgo-jobs` con cola de errores y alarma; worker `VirGo.Worker` (Lambda) con `JobDispatcher` y tres trabajos: `booking.created` (aviso en `notices`), `email.send` (SES) y `quotes.expire` (EventBridge Scheduler diario a las 00:00 de la Ciudad de México).
  - X-Ray activo en las dos Lambdas, logs en JSON con `CorrelationId` y `TraceId`, y tablero `virgo-api`.
  - Bucket privado de medios detrás de CloudFront con OAC.
  - Despliegue *canary* `Canary10Percent5Minutes` con *rollback* por la alarma de errores del alias `live`.
- **Decisiones:** ADR-37 a ADR-51. Se descartó el SDK de X-Ray para .NET: está en mantenimiento y se compiló para AWSSDK v3; el proyecto usa v4 (ADR-40). CloudTrail y IAM Access Analyzer se descartaron por decisión del equipo.
- **Evidencia:** `dotnet build -warnaserror` sin errores; `dotnet test`: 210 de 210 tras integrar `main` (34 unitarias, 45 de integración, 22 de seguridad, 10 de contrato, 96 de base de datos y 3 de rendimiento). Prueba saboteada: sin la publicación en la cola, la prueba de integración falla. `sam validate --lint` válido.
- **Costo estimado (Art. VII.5):**

  | Servicio | Capa gratuita | Estimado al mes |
  |---|---|---|
  | SQS | 1 M solicitudes | $0 |
  | Lambda del worker | Comparte 1 M solicitudes y 400 000 GB-s | $0 |
  | X-Ray | 100 000 trazas | $0 |
  | CloudWatch Dashboards | 3 tableros | $0 |
  | CloudWatch Alarms (4 en total) | 10 alarmas | $0 |
  | CodeDeploy para Lambda | Sin costo | $0 |
  | EventBridge Scheduler | 14 M invocaciones | $0 |
  | SES (*sandbox*) | Créditos del plan | < $0.01 |
  | S3 de medios | Créditos del plan | < $0.03 con 1 GB |
  | CloudFront | 1 TB y 10 M peticiones permanentes | $0 |
  | IAM Identity Center y Organizations | Sin costo | $0 |
  | Bedrock | **Sin capa gratuita**; apagado hasta aprobar el gasto (VII.6) | $0 mientras esté apagado |

- **Pendiente:** aprobar la enmienda v1.3.0 y los specs por PR; desplegar (T9907, T90204, T90304, T90403, T90504, T112); elegir el remitente de SES (`903` P-01); activar IAM Identity Center (T113–T115); decidir el gasto de Bedrock (`906` P-01).

### 2026-11-13 · Auditoría live de Atlas para T1004

- **Autor:** equipo + OpenCode (`qa`, `seguridad`)
- **Módulo / tareas:** `010-contrato-datos` · T1004
- **Qué se hizo:**
  - Se validaron en modo solo lectura `virgo_dev` y `virgo` con `check_schema.py --live`; sin inicializadores, DDL, seeds ni CRUD.
  - `virgo_dev`: 22 colecciones, 0 diferencias, salida 0.
  - `virgo`: 2 colecciones presentes (`users`, `sessions`), 20 faltantes, 2 validadores diferentes, 4 índices faltantes y 26 diferencias, salida 1.
  - TLS verificado con `tls=true`; sin `tlsInsecure` ni overrides de certificado/hostname.
- **Evidencia:** [specs/010-contrato-datos/audit-live-atlas-2026-11-13.md](specs/010-contrato-datos/audit-live-atlas-2026-11-13.md); `check.md` y `task.md` actualizados.
- **Decisiones:** T1004 queda verificado con la comparación live; no se reaplicó `VirGo-Database` `001`.
- **Costo:** $0; no se crearon ni modificaron recursos, usuarios ni documentos.
- **Aprendizaje:** `virgo` está incompleto frente al catálogo; cero diferencias en `virgo_dev` no cubre `validationLevel`, `validationAction` ni documentos.
- **Pendiente:** T1005, T1006, T1007 y la autorización/ejecución del [plan de remediación de `virgo`](../VirGo-Database/docs/PLAN_REMEDIACION_VIRGO.md).

### 2026-11-13 · El plan Free de AWS no incluye CodeDeploy

- **Autor:** Angelica + Claude Code (`devops-aws`)
- **Módulo / tareas:** `900` (T111, T112, T117)
- **Qué pasó:** el despliegue de los servicios nuevos falló al crear la aplicación de CodeDeploy (`SubscriptionRequiredException: The AWS Access Key Id needs a subscription for the service`). CloudFormation canceló el resto y regresó el stack a la versión anterior; la API siguió respondiendo 200.
- **Verificación:** con llamadas de solo lectura se confirmó que SQS, EventBridge Scheduler, SES, CloudFront, X-Ray, CloudWatch y S3 sí están disponibles en el plan Free; solo CodeDeploy no.
- **Decisión:** se quita `DeploymentPreference` y se conserva `AutoPublishAlias: live`. El *rollback* es manual con `aws lambda update-alias`. El *canary* vuelve en T117 al pasar al plan de pago (ADR-50 revisada).
- **Aprendizaje:** antes de agregar un servicio, probar con una llamada de solo lectura (`list-*`) que el plan de la cuenta lo incluye.
- **Segundo intento (2026-11-13):** la validación previa de CloudFormation rechazó el cambio porque la identidad de SES `anyiarguelles34@gmail.com` ya existía fuera del stack (`NAME_CONFLICT_VALIDATION`) y ya estaba verificada. Se quitó `AWS::SES::EmailIdentity` de la plantilla: la identidad es un arranque manual documentado (`903`, ADR-52, T90306).
- **Tercer intento:** SQS rechazó la política con dos colas en una regla (*Each statement in the policy should have exactly one resource*); se separó en una política por cola.
- **Cuarto intento: desplegado** (`UPDATE_COMPLETE`, 2026-11-13). Pruebas en la nube:

  | Servicio | Evidencia |
  |---|---|
  | API | `/health` y `/api/v1/venues` → 200; alias `live` → versión 1; X-Ray `Active` |
  | SQS + worker | `email.send` y `quotes.expire` procesados; `virgo-jobs` y `virgo-jobs-dlq` en 0; mapeo con `ReportBatchItemFailures` |
  | SES | Correo `email-verification` enviado; el log muestra solo `a***@gmail.com`, sin el código |
  | Scheduler | `virgo-quotes-expire` `ENABLED`, `cron(0 0 * * ? *)`, `America/Mexico_City`; `quotes.expire` venció 0 cotizaciones (la base no tiene datos) |
  | S3 + CloudFront | `https://d35ii8qjvt24pn.cloudfront.net`: HTTPS 200, HTTP → 301 a HTTPS, S3 directo 403, encabezados HSTS, `nosniff` y `X-Frame-Options` |
  | X-Ray | 4 trazas en 15 minutos |
  | Tablero y alarmas | `virgo-api` creado; 4 alarmas en `OK` |

- **Pendiente:** probar `booking.created` en la nube cuando la base `virgo` tenga salones y un cliente (T9907).

### 2026-11-13 · Despliegue por GitHub con OIDC

- **Autor:** Angelica + Claude Code (`devops-aws`, `seguridad`); lo pidió Rafael
- **Módulo / tareas:** `900` (T118, T119), `901`
- **Qué se hizo:** `bootstrap.yaml` separa dos roles (ADR-53): `virgo-github-deploy`, que solo actualiza el stack, y `virgo-cfn-exec`, que crea los recursos `virgo-*` de todos los servicios actuales. El presupuesto queda opcional porque `virgo-1usd` ya existe. `api-deploy.yml` despliega con `--role-arn`, pasa `SenderEmail` (antes se perdía el remitente) y falla si falta una variable.
- **Evidencia:** cfn-lint sin hallazgos; Checkov 37 controles en verde y 4 omisiones justificadas en el recurso; `tests/smoke/smoke.sh` pasa contra producción.
- **Pendiente:** crear el stack `virgo-bootstrap` y el *environment* `production` (T119).
- **Stack `virgo-bootstrap` creado** (`CREATE_COMPLETE`): proveedor OIDC de GitHub, `virgo-github-deploy` y `virgo-cfn-exec`.
- **Simulación de permisos** (`aws iam simulate-principal-policy`): `virgo-cfn-exec` puede actualizar las Lambdas, el alias, SQS, roles `virgo-api-prod-*`, el HTTP API, alarmas, el tablero, el bucket de medios, CloudFront, el horario, SNS y logs, y **no** puede crear otros roles, borrar otros buckets ni lanzar EC2. `virgo-github-deploy` puede ejecutar *change sets* de `virgo-api-prod` y pasar `virgo-cfn-exec` solo a CloudFormation; **no** puede tocar otro stack ni modificar la Lambda directamente.
- **Primer despliegue desde GitHub (2026-11-14): falló** en `configure-aws-credentials` con `Not authorized to perform sts:AssumeRoleWithWebIdentity`. El historial de eventos de CloudTrail mostró que GitHub manda el `sub` con los ID inmutables: `repo:virgorent@352551934/VirGO_Backend@1445981483:environment:production`. Se agregó ese valor a la condición del rol (parámetro `GitHubRepositoryWithIds`) y se actualizó el stack `virgo-bootstrap`.
- **Aprendizaje:** cuando OIDC falla, CloudTrail (`lookup-events` con `AssumeRoleWithWebIdentity`) muestra el `sub` real que envió GitHub; no hay que adivinarlo.
- **Segundo y tercer intento desde GitHub:** OIDC ya funcionó (`AssumeRoleWithWebIdentity` OK), pero `sam deploy` falló dentro del runner: con `--template-file .aws-sam/build/template.yaml`, SAM busca `samconfig.toml` junto a la plantilla compilada. Se pasa la ruta absoluta (`$PWD/infra/samconfig.toml`).
- Al reproducirlo con `--no-execute-changeset`, `virgo-cfn-exec` no podía usar la transformación de SAM (la transformación corre con el rol de servicio). Se agregó `cloudformation:CreateChangeSet` sobre `transform/Serverless-2016-10-31` y se actualizó `virgo-bootstrap`. Con eso el *change set* se creó con el rol de ejecución; se borró sin ejecutarlo para que el despliegue lo haga GitHub.
### 2026-11-14 · Borrado de cuenta para prueba cerrada

- **Autor:** Rafael + OpenCode (`dev-dotnet`, `qa`, `seguridad`)
- **Módulo / tareas:** `018` (T1801, T1802)
- **Decisión:** anonimización y desactivación; se conservan referencias históricas de reservas y reseñas.
- **Qué se hizo:** `DELETE /api/v1/users/me` anonimiza la identidad, invalida la contraseña y revoca todas las sesiones activas. No cambia el schema de MongoDB.
- **Evidencia:** build correcto; `AuthTests` 6/6, `MobileContractTests` 11/11 e `InputSecurityTests` 19/19.
- **Pendiente:** PR, revisión humana, humo HTTPS y entrega del contrato a Móvil.

### 2026-11-18 · Landing page en AWS (S3 + CloudFront)

- **Autor:** Angelica + Claude Code (`devops-aws`, `seguridad`)
- **Módulo / tareas:** infraestructura fuera de la API; mismo patrón que el bucket de medios de `904`
- **Qué se hizo:** `infra/landing.yaml` crea el stack `virgo-landing`: bucket `virgo-landing-<cuenta>` privado (bloqueo de acceso público, SSE-S3, `BucketOwnerEnforced`, solo TLS) y CloudFront con OAC, HTTPS obligatorio, HTTP/2 y 3, `PriceClass_100` y la política administrada de cabeceras de seguridad. El contenido es `docs/index.html` y `docs/assets/` de `VirGO_Movil` (PR #16). Los avisos legales y la guía de marca siguen en GitHub Pages porque son Markdown y Play ya conoce sus URL.
- **URL:** https://d2vzpj6yeszxa2.cloudfront.net/
- **Evidencia:**
  - cfn-lint sin hallazgos; Checkov 9 de 9 controles en verde, sin omisiones.
  - `/` 200 `text/html`; video, fuentes, `sitemap.xml` y `robots.txt` 200; ruta inexistente 404.
  - HTTP → 301 a HTTPS; bucket directo 403.
  - Cabeceras: `Strict-Transport-Security`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, `Referrer-Policy` y `X-XSS-Protection`.
- **Cómo se publica una versión nueva** (manual, desde la sesión de la titular):

  ```powershell
  aws s3 sync docs/assets s3://virgo-landing-544413868280/assets --delete --cache-control "public, max-age=604800"
  aws s3 cp docs/index.html s3://virgo-landing-544413868280/index.html --content-type "text/html; charset=utf-8" --cache-control "public, max-age=300"
  aws cloudfront create-invalidation --distribution-id E3M8OP6AVHNZEU --paths "/*"
  ```

- **Costo:** $0. CloudFront tiene 1 TB y 10 millones de peticiones al mes gratis; el sitio pesa unos 1.2 MB.
- **Pendiente:** automatizar la publicación con un workflow y OIDC (un rol con permiso solo de `s3:PutObject`/`DeleteObject` en el bucket y `cloudfront:CreateInvalidation`); registrar la URL en Google Search Console.

### 2026-11-27 · Amenities opcionales en venues

- **Autor:** OpenCode (`dev-dotnet`, `qa`, `arquitecto`)
- **Módulo / tareas:** `101-amenities-opcionales` (T101–T105)
- **Problema:** `MongoVenueRepository.Map` accedía a `amenities` sin protección, aunque el catálogo ejecutable de MongoDB declara ese campo como opcional. Un venue válido sin el campo podía provocar una excepción durante las lecturas HTTP.
- **Corrección:** el mapper devuelve `[]` cuando `amenities` está ausente o no es `BsonArray`; conserva el mapeo actual cuando es un array válido. No cambia catálogo, esquema generado, OpenAPI, DTOs ni contrato.
- **Archivos afectados:**
  - `VirGo-API/specs/101-amenities-opcionales/spec.md`
  - `VirGo-API/specs/101-amenities-opcionales/plan.md`
  - `VirGo-API/specs/101-amenities-opcionales/task.md`
  - `VirGo-API/specs/101-amenities-opcionales/check.md`
  - `VirGo-API/src/VirGo.Infrastructure/MarketplaceRepositories.cs`
  - `VirGo-API/tests/VirGo.UnitTests/MongoVenueMappingTests.cs`
  - `VirGo-API/memoria.md`
- **Evidencia:**
  - Prueba dirigida `MongoVenueMappingTests`: 3/3 en verde.
  - Suite completa `VirGo-API/VirGo.slnx`: 238/238 en verde (96 Database, 45 Unit, 3 Performance, 12 Contract, 25 Security, 57 Integration).
  - `git diff --check`: sin hallazgos.
- **Resultado:** listo para staging selectivo; no se hizo staging, commit, push ni PR.
- **Pendiente:** PR, revisión humana, checks requeridos, despliegue y humo HTTPS.
- **Limitaciones:** el test unitario invoca el mapper privado por reflexión para evitar `InternalsVisibleTo`; las factories de integración usan persistencia en memoria y no reproducen el documento Mongo sin `amenities`. No se ejecutó init de MongoDB, ni se conectó a Atlas/AWS/SSM/producción.
- **Costo:** $0.

### 2026-11-29 · Redis con Upstash e invalidación del catálogo

- **Autor:** Karasu (líder) + Claude.
- **Módulo / tareas:** `098-cache-redis` (T9805, T9806; P-01).
- **Decisión:** Karasu eligió **Upstash gratis** como proveedor de Redis (excepción externa del Art. VII), frente a ElastiCache, que exige VPC y NAT (~US$32/mes).
- **Qué se hizo:**
  - ADR-37: versión del catálogo en la llave de cada lista. Editar o publicar un salón borra `cache:venues:version`, así que las listas con cualquier filtro se vuelven a leer. Antes solo se borraba la lista sin filtros.
  - `RedisCacheTests` (3 pruebas) contra un Redis real por TLS; se activan con `VIRGO_TEST_REDIS` y se omiten sin ella.
  - Se corrigió el nombre del parámetro: `/virgo/prod/Redis/ConnectionString` (el plan decía `/virgo/prod/redis-url`, que la API no lee). No hace falta cambiar `template.yaml`.
- **Evidencia:** Unit 49/49, Integration 88/88 (+3 omitidas), Security 38/38, Contract 24/24; compilación sin advertencias.
- **Costo:** $0.
- **Pendiente:** crear la base en Upstash, guardar la conexión en SSM, correr CA-04 y desplegar (Esau).

### 2026-11-29 · Upstash conectado a producción (SSM)

- **Autor:** Karasu (líder) + Claude.
- **Módulo / tareas:** `098-cache-redis` (T9803, T9804, CA-04).
- **Qué se hizo:** Karasu creó la base gratuita `virgo-cache` en Upstash (AWS `us-east-1`, TLS). `RedisCacheTests` pasó 3/3 contra ella. Como la contraseña llegó a mostrarse en el chat, se **rotaron las credenciales**: se comprobó que la anterior es rechazada y la nueva responde `PING`. Con autorización de Karasu se creó `/virgo/prod/Redis/ConnectionString` (SecureString, `alias/aws/ssm`, versión 1) desde un archivo local fuera del repositorio; el valor no se mostró ni quedó en el historial.
- **Lección:** la contraseña de Redis en Upstash está en **Connect → TCP**; el token de **REST** es otra credencial y da `WRONGPASS`. Copiar con el ojo cerrado y nunca compartir capturas con la contraseña visible.
- **Costo:** $0.
- **Pendiente:** la Lambda toma el parámetro en su siguiente arranque en frío o despliegue; luego medir comandos en Upstash (T9807).

### 2026-11-29 · Corrección: credencial de solo lectura en SSM

- **Autor:** Karasu (líder) + Claude.
- **Problema:** tras rotar las credenciales de Upstash, la URL copiada era la de **solo lectura** (`default_ro`, casilla «Read-Only Token» marcada) y así se guardó en `/virgo/prod/Redis/ConnectionString` (versión 1). La API seguía funcionando (fallo abierto), pero la caché no podía escribir.
- **Cómo se detectó:** `RedisCacheTests` pasó 1/3 (solo la prueba que no depende de escribir), aunque el `PING` respondía.
- **Corrección:** con la credencial completa, `RedisCacheTests` 3/3; el parámetro se reemplazó (versión 2) y se verificó que ya no usa `default_ro`. El script local de conexión ahora rechaza credenciales `*_ro`.
- **Lección:** un `PING` no prueba escritura; validar siempre con `RedisCacheTests` antes de guardar en SSM.

### 2026-11-29 · Compresión de respuestas (spec 102)

- **Autor:** Karasu (líder) + Claude.
- **Módulo / tareas:** `102-compresion-respuestas` (T10201–T10204). **Aprobado por Karasu** («Apruebo 102 y 103», 2026-11-29).
- **Origen:** la auditoría con los prompts de evaluación v2 del profesor marcó *payload compression* como faltante.
- **Qué se hizo:** `ResponseCompression` con Brotli (preferido) y Gzip, nivel `Fastest`, para `application/json` y `application/problem+json`. Se excluye `/api/v1/auth` porque sus respuestas llevan tokens (BREACH). La prueba de humo verifica el catálogo comprimido en producción.
- **Evidencia:** 7 pruebas nuevas en `CompressionTests`; todas las suites en verde (306 pruebas); el adaptador de Lambda registra `gzip`, `deflate` y `br`.
- **Costo:** $0.
- **Pendiente:** revisión del PR, despliegue y humo (CA-06).

### 2026-11-29 · Paginación de listados (spec 103)

- **Autor:** Karasu (líder) + Claude.
- **Módulo / tareas:** `103-paginacion-listados` (T10301–T10306). **Aprobado por Karasu** («Apruebo 102 y 103», 2026-11-29). Depende de `098` (PR #61).
- **Origen:** los listados cortaban en 100 sin forma de pedir más; la auditoría con los prompts v2 del profesor marcó la paginación como faltante.
- **Qué se hizo:** `page` (1–500) y `pageSize` (1–100, por defecto 100) en `GET /venues`, `/quotes`, `/bookings` y `/events`; respuesta `data` + `page: { number, size, hasMore }`; `Skip` + `Limit(pageSize + 1)` con orden estable (`_id` como desempate); la página entra en la llave de caché del catálogo. Se quitó el `PageRequest` sin uso de `Result.cs` (andamiaje de `000`).
- **Compatibilidad:** sin parámetros la app recibe lo mismo que hoy; la app ignora campos desconocidos.
- **Evidencia:** 24 pruebas nuevas; todas las suites en verde.
- **Costo:** $0.
- **Pendiente:** revisión del PR (después de #61), avisar a Móvil y desplegar.

### 2026-11-29 · Moderación de texto (spec 104)

- **Autor:** Karasu (líder) + Claude.
- **Módulo / tareas:** `104-moderacion-texto` (T10401–T10404). **Aprobado por Karasu** («Apruebo 104», 2026-11-29).
- **Origen:** los prompts de evaluación v2 del profesor preguntan si se valida que no se suba texto inapropiado; la API solo validaba longitudes.
- **Qué se hizo:** `TextModeration` con lista embebida (`Moderation/blocklist.txt`, palabras exactas y raíces), comparación por palabra completa y normalización de acentos (conservando la ñ), números/símbolos que imitan letras, letras repetidas, letras separadas y plurales. Se aplica en 14 campos de registro, salones, bloqueos, eventos, invitados, pendientes, cotizaciones y respuesta del dueño; responde 400 con `errors.<campo> = ["Contiene palabras no permitidas."]` sin repetir el texto.
- **Falsos positivos evitados:** «vergüenza» (se quitó la raíz `vergue*`), «disputa», «computadora», «escultura», «Calcuta», «Jardín El Vergel», «pinche de cocina».
- **Evidencia:** 64 pruebas nuevas (48 unitarias, 16 de integración); todas las suites en verde.
- **Costo:** $0.
- **Pendiente:** revisión del PR; reseñas y chat deben usar `TextModeration` cuando se implementen.

### 2026-11-29 · Pruebas de aceptar, rechazar y vencer cotizaciones

- **Autor:** Karasu (líder) + Claude.
- **Módulos:** `063`, `064`, `065`. Origen: la auditoría con los prompts v2 del profesor encontró 6 endpoints sin ninguna prueba; los 3 de disponibilidad y bloqueos (`031`–`033`) ya los cubre el PR #55 de Cesar.
- **Qué se hizo:** `QuoteDecisionTests` (22 casos): aceptar y rechazar una cotización respondida; 409 si no hay respuesta o si ya se decidió; 404 a otro cliente y con id inválido o inyectado; 403 al propietario; 401 sin token; ningún rol de la app puede vencer; y el contrato con Móvil (reservar después de `/accept` responde 400).
- **Hallazgos:**
  - `063` RF-04 (`Idempotency-Key` al aceptar) y RF-05 (vigencia de 15 días) **no están implementados**.
  - `065`: `/expire` exige el rol `admin`, que **no existe**; nadie puede llamarlo. Las cotizaciones vencen con el worker.
- **Evidencia:** Integration 129/129 (+3 omitidas sin Redis); demás suites en verde.
- **Costo:** $0.
- **Pendiente al abrir el hallazgo:** retirar `/expire` e implementar RF-04 y RF-05 de `063` (seguimiento registrado abajo).

### 2026-12-02 · Idempotencia y vigencia de respuestas de cotización (specs 063/065/905)

- **Qué se hizo:** `/accept` requiere `Idempotency-Key` (1–128 caracteres); el mismo key repite el 200 y otro key sobre la misma cotización responde 409. La aceptación y la reserva respetan `response.validUntil` (15 días después de la respuesta del propietario).
- **Vencimiento:** worker `quotes.expire` expira respuestas vencidas o cotizaciones cuya fecha de evento ya pasó; se retiró el endpoint HTTP `/expire`.
- **Persistencia:** `acceptanceIdempotencyKey` opcional, máximo 128 caracteres, en `quotes`.
- **Evidencia local:** build sin advertencias; Integration 189/189 (+3 omitidas sin Redis), Unit 61/61, Database 101/101, Contract 24/24, Security 38/38, Performance 3/3; export de esquema 22/22 y validador 0 diferencias.
- **Pendiente:** revisión, CI, merge y prueba tras despliegue.

### 2026-12-02 · Salones cercanos a la ubicación (spec 111)

- **Autor:** Karasu (líder) + Claude.
- **Aprobación:** Karasu aprobó `111` («sí, apruebo los dos specs», 2026-12-02) junto con el cambio de `906` (IA con Gemini). Decidió el mapa MapLibre + OpenFreeMap para la app ($0, sin llave).
- **Qué se hizo:** `Venue.Coordinates` (GeoJSON `[lng, lat]`), lectura de `venues.location`, `ListNearbyAsync` con `$geoNear` (MongoDB) y Haversine (memoria). `GET /venues` acepta `lat`, `lng` y `radiusKm` (0.5–50, 10 por defecto); la lista y el detalle devuelven `location` y, en búsquedas por cercanía, `distanceKm`.
- **Privacidad:** las búsquedas por cercanía no usan la caché de Redis ni se registran.
- **Evidencia:** 16 pruebas nuevas; todas las suites en verde. `$geoNear` se verifica con humo en producción.
- **Costo:** $0. Sin cambios de esquema (el índice `location_2dsphere_status_1` ya existía).
### 2026-12-02 · IA con Gemini gratuito (spec 906)

- **Autor:** Karasu (líder) + Claude.
- **Módulo / tareas:** `906-ia-bedrock` v0.2.0 (T90601–T90603). **Aprobado por Karasu** («sí, apruebo los dos specs, arranca con Gemini», 2026-12-02).
- **Decisión:** Gemini en plan gratuito, sin facturación en el proyecto de Google; **Bedrock queda apagado**. Nunca se activa «Configurar la facturación». `gemini-2.5-flash-lite` no está disponible para cuentas nuevas; se usa `gemini-3.5-flash-lite`.
- **Qué se hizo:** `POST /api/v1/ai/ideas` (200) y `POST /api/v1/assistant/messages` (201) con el contrato que ya consume Móvil; límite de 20 peticiones por persona al día (429) y tope global de 500 (503); apagado por defecto (503); filtro de correos, teléfonos y tarjetas; contexto del evento sin nombres; salida JSON con esquema; la API no guarda conversaciones.
- **Secreto:** `/virgo/prod/Gemini/ApiKey` (SecureString). No se registra en logs ni en URL.
- **Evidencia:** pruebas unitarias y de integración con proveedor falso; prueba real del formato de petición (200, JSON válido, 73–224 *tokens*).
- **Costo:** $0.
- **Pendiente:** tras desplegar, crear `/virgo/prod/Assistant/Enabled = true` con acuerdo de Karasu y hacer el humo (CA-03).
### 2026-12-02 · Borrado definitivo de cuenta (spec 018 v1.1.0)

- **Autor:** Karasu (líder) + Claude.
- **Módulo / tareas:** `018-delete-users-me` (T1804–T1806). Implementación pedida por Karasu mientras el equipo revisa otros PRs. **Reglas aprobadas por Karasu** («sí, apruebo las reglas del 018», 2026-12-03).
- **Antes:** `DELETE /users/me` solo anonimizaba al usuario; sus eventos, salones y avisos seguían en la base y el correo no podía volver a usarse.
- **Qué se hizo:** se borra el usuario y todo lo que solo le pertenece. Las cotizaciones y reservas que la otra parte necesita se conservan con «Cuenta eliminada» y un id aleatorio nuevo; las cotizaciones abiertas vencen. Con una reserva activa futura (como cliente o en sus salones) responde 409 y no borra nada. En MongoDB todo ocurre en una transacción; los salones salen del caché del catálogo.
- **Evidencia:** `AccountDeletionTests` (8 casos) y `AuthTests` en verde.
- **Costo:** $0.
- **Pendiente:** que Móvil muestre el 409; humo en producción con una cuenta de prueba.
### 2026-12-03 · Chat entre cliente, salón y proveedor (specs 084–089)

- **Autor:** Karasu (líder) + Claude.
- **Módulos:** `084`–`089`. **Aprobados por Karasu** («sí apruebo los specs», 2026-12-03), para que los tres perfiles conversen en la evaluación.
- **Qué se hizo:** `GET/POST /conversations`, `GET /conversations/{id}`, `GET/POST /conversations/{id}/messages` y `PATCH /conversations/{id}/read`. Solo el cliente abre conversaciones (con un salón o proveedor publicado); una por cliente y destino (si ya existe se devuelve con 200). Solo los dos participantes la ven; los demás reciben 404. Mensajes de 1 a 1000 caracteres con moderación de texto. Cada mensaje crea un aviso `message` para la otra persona. Formato según `ConversationDtos.kt` de Móvil (`target`, `clientName`, `lastMessage`, `lastAt`, `unread`; mensajes con `mine`).
- **Proveedores:** el destino `provider` se resuelve leyendo la colección `providers` en MongoDB; funcionará cuando exista el PR de proveedores.
- **Evidencia:** `ConversationsTests` 11/11; demás suites en verde.
- **Costo:** $0.
- **Pendiente:** humo en producción.
### 2026-12-03 · Proveedores: catálogo, perfil y agenda (specs 034–041)

- **Autor:** Karasu (líder) + Claude.
- **Módulos:** `034`–`041`. **Aprobados por Karasu** («sí apruebo los specs», 2026-12-03), para que el rol proveedor funcione en la evaluación. `042` (borrar servicio) sigue pendiente de decisión y no se implementó.
- **Qué se hizo:** `GET /providers` (publicados, filtros `category` y `zone`, paginado), `GET /providers/{id}`, `GET /providers/{id}/reviews` (lectura de `reviews`), `GET/POST/PATCH /providers/me` (un perfil por usuario: 409 el segundo; se crea en `draft`; `PATCH` acepta `gallery` y `status`), `GET/POST /providers/me/gigs` y `PATCH /providers/me/gigs/{id}`. Los servicios que se empalman el mismo día se avisan en `overlaps` (no se impiden). La portada (`coverUrl`) es la foto con menor `order`.
- **Seguridad:** rol `provider` (403 a otros roles), 404 a perfiles en borrador, ajenos o con id inválido; validación por campo con los límites del esquema y moderación de texto.
- **Evidencia:** `ProvidersTests` (23 casos) y las demás suites en verde.
- **Costo:** $0.
- **Pendiente:** `users.providerId` (RF-04 de 037) no se actualiza; la relación vive en `providers.userId` (índice único). Filtros `minPrice`, `maxPrice`, `rating` y `q` de 034 no se implementaron.
### 2026-12-03 · Subida de fotos con URL prefirmada (spec 904 v0.2.0)

- **Autor:** Karasu (líder) + Claude.
- **Módulo / tareas:** `904-medios-s3-cloudfront` (T90405–T90406). **Aprobado por Karasu** («sí a todo», 2026-12-03).
- **Decisión:** la foto no pasa por la API: Lambda acepta hasta 6 MB por petición y una foto de 5 MB en base64 pesa ~6.7 MB. La API entrega una URL prefirmada de `PUT` (5 min, tipo fijo) y luego confirma revisando tamaño y bytes reales (JPG `FF D8 FF`, PNG `89 50 4E 47…`); si no cumple, borra el archivo.
- **Qué se hizo:** `POST /api/v1/uploads` (201) y `POST /api/v1/uploads/confirm` (200), roles `owner` y `provider`; llave `uploads/{carpeta}/{hash}/{uuid}.{ext}` sin el id interno; `Media__Bucket` y permiso solo sobre `uploads/*`; 503 sin bucket.
- **Evidencia:** `UploadTests` (unitarias e integración) y suites en verde.
- **Costo:** $0 (CloudFront siempre gratis hasta 1 TB; S3 con créditos).
- **Pendiente:** despliegue del stack (Esau) y subida real desde el teléfono (CA-07).
### 2026-12-02 · Aprobación de Favoritos y Avisos

- **Autor:** Karasu (aprobación) + OpenCode (`dev-dotnet`, `qa`).
- **Módulos:** `081`–`083` (Favoritos), `090`–`092` (Avisos). **Aprobados por Karasu (2026-12-02).**
- **Decisión de ramas:** los PR de trabajo se abren contra `develop`; `main` solo recibe PRs desde `release`. `feat/081-083-favorites` parte del commit `1e0cf74`, que coincide con `origin/develop`; no requiere recrearse ni rebasarse.
- **Contrato aprobado:** Favoritos es para `client`, acepta `targetType=venue|provider`, filtra por `sub`, y el duplicado responde 409 por el índice único `userId_1_targetType_1_targetId_1_unique`. GET Favoritos y GET Avisos usan `page`/`pageSize` y `page: { number, size, hasMore }` del spec 103. Avisos aplica a `client`, `owner` y `provider`, limita todas las operaciones al claim `sub` y expone `kind` como `type` y `readAt` para coincidir con `NoticesResponseDto`.
- **Evidencia de contrato móvil:** `FavoritesResponseDto` contiene `data: List<FavoriteDto>` con `targetType`, `targetId`, `name`, `photoUrl`, `rating`; `NoticesResponseDto` contiene `data: List<NoticeDto>` con `id`, `type`, `title`, `body`, `readAt`, `createdAt`. La app ignora el campo adicional `page`.
- **Evidencia de datos:** `db/schema/favorites.json` define el índice único mencionado; `db/schema/notices.json` define TTL sobre `purgeAt` a 90 días.
- **Qué se implementó:** `GET/POST/DELETE /favorites` y `GET/PATCH /notices`, `POST /notices/read-all`; aislamiento por cuenta, duplicados de favoritos como 409, paginación 103, conversión de `kind` a `type`, y `readAt` persistido/idempotente.
- **Evidencia:** `dotnet build VirGo.slnx -c Release --no-restore -warnaserror` sin advertencias; `dotnet test VirGo.slnx -c Release --no-build`: Integration 207 aprobadas (+3 Redis omitidas), Unit 109, Database 101, Contract 24, Security 38 y Performance 3 (482 aprobadas en total). Cuatro pruebas nuevas en `FavoritesAndNoticesTests`; `git diff --check` sin errores.
- **Limitación de verificación:** MongoDB remoto/Testcontainers y humo HTTPS no ejecutados; el proyecto no tiene suite de Testcontainers configurada. Los flujos HTTP se verificaron con repositorios en memoria.
- **PR:** <https://github.com/virgorent/VirGO_Backend/pull/75>, base `develop`.
- **CI remoto (2026-12-03):** checks de build/test, esquema, IaC, CodeQL, Semgrep, SonarCloud, ZAP, Gitleaks, dependency review y quality gate en verde.
- **Pendiente:** completar verificación Testcontainers cuando haya Docker, obtener revisión aprobada, enviar JSON probado a Móvil y ejecutar el humo tras despliegue autorizado. No se despliega desde esta sesión.

### 2026-12-03 · Hallazgos de la revisión de Rafa en proveedores (#79)

- **Filtros de 034 (RF-02):** se agregan `minPrice`, `maxPrice` (sobre los paquetes), `rating` (promedio mínimo) y `q` (nombre o descripción; el texto se escapa antes de usarlo como expresión regular). `cursor`/`limit` se cubren con `page`/`pageSize` del spec 103.
- **`users.providerId` (RF-04 de 037):** crear el perfil liga al usuario con su proveedor.
- **Empalme nocturno:** el aviso de empalme revisa el día anterior y el siguiente; un servicio de 22:00 a 03:00 se empalma con otro de 01:00 del día siguiente.
- **Evidencia:** 15 pruebas nuevas en `ProvidersTests`; Integration 241/241 (+3 omitidas sin Redis).

### 2026-12-03 · Hallazgos de la revisión de Rafa en la integración (#80)

- **Fotos (P1):** la subida va a `pending/` con `Content-Length` firmado (S3 rechaza otro tamaño); al confirmar, lo validado pasa a `uploads/` y lo no confirmado expira a 1 día por regla de ciclo de vida. La Lambda solo escribe en `uploads/` lo ya validado.
- **Chat con proveedor (P1):** el resolvedor usa `IProviderRepository` en MongoDB y en memoria.
- **Borrado en memoria (P2):** también borra perfil de proveedor, servicios, favoritos, conversaciones y mensajes; las cotizaciones hacia proveedores vencen.
- **Carrera al borrar cuenta (P1):** la revisión de reservas activas y la lectura de ids ocurren dentro de la misma transacción que el borrado.
- **Evidencia:** Unit 160, Integration 290 (+3 omitidas sin Redis), Security 38, Contract 24, Database 101.

### 2026-12-03 · `112` Reenviar el código de verificación del correo

- **Autor:** ccabrera-dev8 + Claude Code.
- **Aprobación:** ccabrera-dev8 («Sí, hazlo»). Karasu revisa en el PR.
- **Qué:** `POST /api/v1/auth/email/verify/request {email}` responde siempre 204 y manda un código nuevo solo si la cuenta existe y no está verificada, con un enfriamiento de 1 minuto. Reutiliza `PasswordRecoveryHandler.RequestAsync` y la cola de correos.
- **Por qué:** la app (`045`) abre la verificación desde Perfil y en producción no llegaba nada, porque la ruta daba 404.
- **Evidencia:** Unit 163, Integration 291 (+3 omitidas), Contract 24, Security 38.

### 2026-12-03 · Formulario de contacto (spec 096)

- **Autor:** Karasu (líder) + Claude. **Aprobado por Karasu** («sí a todo, … programa el 096», 2026-12-03).
- **Qué se hizo:** `POST /api/v1/contact` con o sin sesión (con sesión guarda `userId`); valida nombre, correo y mensaje (10–1000) y aplica el filtro de texto; límite de 5 envíos por IP y 3 por correo por hora (429), con llaves en hash. Lo consume la pantalla de Ayuda de Móvil (`047`).
- **Evidencia:** `ContactTests` (8 casos); Unit 163, Integration 299 (+3 omitidas sin Redis), Security 38, Contract 24, Database 101.
- **Costo:** $0.

### 2026-12-07 · Notificaciones push con FCM (spec 105)

- **Autor:** Karasu (líder) + Claude. **Aprobado por Karasu** («sí, programa las notificaciones push», 2026-12-07).
- **Qué se hizo:** `POST /api/v1/devices` y `DELETE /api/v1/devices/{deviceId}`; colección `devices` (token único, máximo 10 por persona). Push asíncrono por la cola: cotización creada (dueño), cotización respondida (cliente), reserva creada (cliente y dueño), reserva confirmada o cancelada por el dueño (cliente, RF-14) y mensaje de chat (otro participante, RF-13). Cada evento crea también su aviso interno.
- **FCM HTTP v1 sin SDK:** el worker firma un JWT RS256 con la cuenta de servicio de SSM, guarda el token de acceso ~50 min y borra los tokens rechazados (`UNREGISTERED`). Sin cuenta configurada, el envío se apaga sin fallar.
- **Privacidad:** el cuerpo visible es genérico; nunca lleva nombres, montos ni el texto del mensaje.
- **Evidencia:** Unit 178, Integration 324 (+3 omitidas sin Redis), Security 38, Contract 28, Database 106.
- **Pendiente:** el cliente Android (PR de Móvil); desplegar y crear la colección `devices` en producción; prueba con un teléfono real.

### 2026-12-08 · Moderación de fotos con Amazon Rekognition (spec 907)

- **Autor:** Karasu (líder) + Claude. **Aprobado por Karasu** («sí, apruebo, hazlo con Rekognition», 2026-12-08).
- **Qué se hizo:** `POST /api/v1/uploads/confirm` revisa la foto con Rekognition `DetectModerationLabels` (sobre el objeto en `pending/`, sin descargarlo) antes de publicarla. Bloquea con confianza ≥ 70: `Explicit`, `Violence`, `Visually Disturbing`, `Hate Symbols`, `Rude Gestures` y la desnudez íntima no explícita; permite traje de baño, besos, alcohol y torsos descubiertos. Bloqueada → 400 `errors.file` sin nombrar la etiqueta y se borra; Rekognition caído o > 5 s → 503 y no se publica (falla cerrada).
- **IaC:** `rekognition:DetectModerationLabels` (`Resource: "*"`, la acción no admite permisos por recurso) en la API. ADR-54 a ADR-56 en el plan.
- **Costo:** capa gratuita de 1,000 imágenes al mes por 12 meses; después ~US$0.001 por imagen. Cuenta nueva: revisar **Billing → Credits** y crear una alerta de AWS Budgets.
- **Evidencia:** Unit 201, Integration 335 (+3 omitidas sin Redis), Security 38, Contract 32, Database 106 (+4 omitidas).
- **Pendiente:** desplegar (cambia IAM) y probar una foto real desde el teléfono; Móvil puede mostrar el mensaje del servidor en vez del texto genérico de imagen inválida.

### 2026-12-09 · Verificación en dos pasos por correo (spec 113)

- **Autor:** Karasu (líder) + Claude. **Aprobado por Karasu** (2026-12-08, «sí, apruebo las tres»).
- **Qué se hizo:** MFA opcional por correo. Con `mfaEnabled`, `POST /auth/login` responde `{ mfaRequired: true, mfaToken, expiresInSeconds: 600 }` sin tokens y manda un código de 6 dígitos; `POST /auth/mfa/verify` lo canjea por la respuesta de login normal; `POST /auth/mfa/resend` reenvía (1 por minuto, máximo 3). La cuenta lo activa con `POST /users/me/mfa/enable` + `confirm` y lo desactiva con `disable` (pide contraseña); `GET /users/me` incluye `mfaEnabled`. El login normal agrega `mfaRequired: false`.
- **Datos:** colección nueva `mfaChallenges` (solo hashes SHA-256, TTL en `expiresAt`, únicos en `tokenHash` y `(userId, purpose)`) y `users.mfaEnabled`; espejo en `VirGo-Database`. ADR-57 a ADR-60 en el plan.
- **Evidencia:** Unit 214, Integration 343 (+3 omitidas sin Redis), Security 38, Contract 37, Database 112 (+4 omitidas); `VirGo-Database` 82/82.
- **Pendiente:** revisión; crear `mfaChallenges` y actualizar el validador de `users` en producción (`apply_schema.py --apply`) antes de desplegar; pantalla del código en Móvil. Cierra el control «MFA» de las auditorías cuando esté en producción.

### 2026-12-09 · Borrar evento, borrar servicio de agenda y editar o borrar reseña (specs 042, 047, 076 y 077)

- **Autor:** ccabrera-dev8 + Claude. **Aprobado por ccabrera-dev8** («Sí, los cuatro», 2026-12-09); las decisiones abiertas de cada spec quedaron resueltas ahí.
- **Qué se hizo:**
  - `DELETE /api/v1/events/{id}`: baja definitiva con invitados y pendientes. Cotizaciones y reservas conservan su `eventId` como historial.
  - `DELETE /api/v1/providers/me/gigs/{id}`: solo servicios capturados a mano; uno con `quoteId` responde 409.
  - `PATCH /api/v1/reviews/{id}` (`stars` y/o `text`, con moderación) y `DELETE /api/v1/reviews/{id}`: solo la persona autora; ajena o inexistente responde 404. El rating del salón se recalcula desde las reseñas que quedan, en la misma transacción.
  - Las listas de reseñas añaden `mine` para quien consulta con sesión, sin exponer el id del autor.
- **Sin cambios de esquema:** no se agregan campos ni colecciones.
- **Evidencia:** Unit 201, Integration 341 (338 pasan, 3 omitidas sin Redis), Security 38, Contract 32, Database 110 (106 pasan, 4 omitidas).
- **Costo:** $0.
- **Pendiente:** revisión del PR y desplegar con `api-deploy`.

### 2026-12-09 · `113` Denuncias, bloqueos, editar perfil y cambiar contraseña

- **Qué:** `POST /reports`, `GET/POST/DELETE /blocks`, `PATCH /users/me`, `POST /auth/password/change`; el chat responde `403` con bloqueo y expone `otherUserId`. Colecciones `reports` y `blocks` (23 → 25).
- **Por qué:** Google Play exige denunciar y bloquear en apps con contenido de usuarios; editar perfil y cambiar contraseña no existían.
- **Verificación:** `dotnet test` 746 correctas; `VirGo-Database` 82/82.
- **Pendiente:** aprobación del spec y del PR; `api-deploy`.

### 2026-12-09 · Resolución del conflicto de integración del PR #123

- **Autorización:** Cesar («resuélvelo», 2026-12-09).
- **Qué:** integrar `develop`, que ya contiene el PR #117, en la rama del PR #123. Se conservan completas las dos entradas anteriores de esta bitácora; no se modifica código para resolver el conflicto.
- **Verificación:** revisión de los archivos sin fusionar y `git diff --check`; el CI del nuevo commit debe validarse antes de fusionar #123.
- **Pendiente:** checks del PR, promoción por PR `develop → release → main` y despliegue autorizado.
### 2026-12-09 · AWS WAF delante de la API con CloudFront (spec 908)

- **Autor:** Karasu (líder) + Claude. **Aprobado por Karasu** («sí, apruebo las tres», 2026-12-08), con la condición de no generar cargos.
- **Qué se hizo:** `ApiDistribution` (CloudFront, sin caché, `Authorization` reenviado, sin `Host`) delante del HTTP API; Web ACL `virgo-api-waf` con 4 reglas (límite 1 000/5 min por IP, `CommonRuleSet` con `SizeRestrictions_BODY` en Count, `KnownBadInputs`, `AmazonIpReputationList`) condicionado a `EnableWaf` (variable `ENABLE_WAF`, por defecto `false`). CloudFront agrega `X-Origin-Verify` (secreto en SSM); la API lo comprueba en tiempo constante, toma la IP real de `CloudFront-Viewer-Address` y, con `Security:RequireOriginVerify`, responde 403 a la URL directa.
- **Costo:** US$0 con la distribución en el plan Free de tarifa fija de CloudFront (incluye WAF hasta 5 reglas). El WAF no se crea hasta suscribir el plan, para no pagar horas en pago por uso. Alerta: presupuesto `virgo-1usd`.
- **Evidencia:** Unit 201, Integration 366 (+3 omitidas sin Redis), Security 56, Contract 32, Database 115 (+4 omitidas); `cfn-lint`, `sam validate --lint` y Checkov (0 fallas) en local.
- **Pendiente:** pasos 0–7 de la spec (secreto en SSM y `virgo-bootstrap` por Karasu, deploy sin WAF, suscripción al plan Free, `ENABLE_WAF=true`, app 0.3.4 con la URL de CloudFront y *pinning* revisado, `RequireOriginVerify=true`). Cierra el control «WAF» de `auditorias/backend.md` tras el paso 4.
