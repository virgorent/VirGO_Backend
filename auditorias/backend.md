# Auditoría previa — Backend (VirGO_Backend)

| Campo | Valor |
|---|---|
| Base | Prompts de evaluación v2 (18/11/2026), sección 1 |
| Código auditado | `develop` / `main` en `c2a5858` (desplegado como `9d92fd8` en `main`) |
| Fecha | 2026-12-03 |
| Elaboró | Karasu + Claude |

> **Nota para quien audite (opencode u otra herramienta):** cada fila indica la evidencia y cómo comprobarla. Los conteos de pruebas son de la corrida local del 2026-12-03 sobre `c2a5858` y del CI del PR #80 (todos los checks en verde). Si el último run de `API CI` en `develop` sigue en verde, puedes citarlo en vez de repetir las suites. Lo marcado como **No** o **Parcial** está pendiente de verdad.

## 1. Infraestructura y despliegue

| # | Pregunta | Respuesta | Evidencia |
|---|---|---|---|
| 1 | Nube | **AWS** (cuenta `us-east-1`) | `VirGo-API/infra/template.yaml` |
| 2 | ¿Se despliega en la nube? | **Sí.** API .NET 10 en **AWS Lambda** detrás de **API Gateway HTTP**: `https://rcof55a3c9.execute-api.us-east-1.amazonaws.com` | Workflow `API Deploy` en verde sobre `main` (03/12/2026); `GET /health` → 200 |
| 3 | Servicios externos fuera de la nube principal | **MongoDB Atlas** (base de datos), **Upstash Redis** (caché y contadores), **Gmail SMTP** (correos), **Google Gemini API** (asistente con IA; se quitan correos, teléfonos y tarjetas antes de enviar) | `memoria.md`; parámetros SSM `/virgo/prod/*`; `src/VirGo.Infrastructure/Ai/GeminiTextGenerator.cs` |
| 19 | Instancias de despliegue | **1 función Lambda** para la API + **1 función Lambda** worker (cola SQS). Escala automática; sin servidores fijos | `template.yaml` |
| 26 | ¿Load Balancer? | **No hay ALB/ELB.** API Gateway reparte las peticiones a Lambda | `template.yaml` |
| 27 | IaC | **Sí: AWS SAM / CloudFormation**, validado en CI con cfn-lint y Checkov | `infra/template.yaml`, `infra/.checkov.yaml`, job `api-iac` |
| 28 | ¿SSL/TLS? | **Sí.** HTTPS en API Gateway y en CloudFront; la app fija certificados | `curl -sI <url>/health` |
| 29 | Arquitectura | **Monolito modular con API REST** (Clean Architecture: Api → Application → Domain, Infrastructure) + worker de colas. No es microservicios | `VirGo-API/src/` |
| 30 | ¿Imágenes en CDN? | **Sí: Amazon CloudFront** sobre un bucket S3 privado (Origin Access Control). Subida por URL prefirmada con tamaño firmado; solo JPG/PNG ≤ 5 MB tras revisar los bytes | `template.yaml` (`MediaBucket`, `MediaDistribution`); spec `904` |
| 31 | Observabilidad | **Sí: Amazon CloudWatch** (logs y métricas de Lambda y API Gateway); logs estructurados sin datos personales | spec `902`; `template.yaml` |
| 34 | Versionamiento | **Sí.** API versionada en la ruta (`/api/v1`), Git con flujo `develop → release → main` protegido por rulesets y check `branch-flow` | `.github/workflows/branch-flow.yml`; `docs/RAMAS.md` |

## 2. Seguridad (DevSecOps)

### 2.1 Controles implementados

| Control | Herramienta / implementación | Dónde |
|---|---|---|
| SAST | **CodeQL** (C#) y **Semgrep** con reglas propias | `api-codeql.yml`, `.semgrep/semgrep.yaml`, job `api-semgrep` |
| Calidad + cobertura | **SonarCloud** con quality gate | job `api-sonarcloud` |
| DAST | **OWASP ZAP** baseline contra la API levantada en CI | job `api-zap` |
| Secretos | **Gitleaks** en cada PR y push; secretos solo en **SSM Parameter Store** (SecureString) y GitHub Secrets | `security.yml`; SSM `/virgo/prod/*` |
| Dependencias | **Dependabot** + **dependency-review** (bloquea vulnerabilidades altas) | `security.yml`, `.github/dependabot.yml` |
| IaC | **cfn-lint** y **Checkov** | job `api-iac` |
| Validación de entradas | Validación por campo con Problem Details (400), longitudes máximas en cada campo, `$jsonSchema` en MongoDB, filtro de texto inapropiado (spec `104`) | controladores; `db/schema/*.json` |
| AuthN / AuthZ | JWT con expiración, refresh tokens con *hash*, roles (`client`, `owner`, `provider`), 404 para recursos ajenos, bloqueo tras intentos fallidos | `AuthController`, `LoginHandler` |
| Rate limiting | Límite global por IP + límites propios (IA 20/día por persona, contacto 5/h por IP) | `Program.cs`; specs `906`, `096` |
| Cabeceras / transporte | HTTPS obligatorio, compresión, CORS cerrado (app nativa) | `Program.cs` |
| Mínimo privilegio | Rol de Lambda acotado (S3 solo `pending/*` y `uploads/*`, SQS de su cola, SSM de su prefijo); despliegue por **OIDC** sin llaves largas | `template.yaml`, `api-deploy.yml` |
| Privacidad | Borrado definitivo de cuenta (spec `018`), datos anonimizados para la otra parte, sin PII en logs | `MongoAccountEraser.cs` |

### 2.2 Respuestas

| # | Pregunta | Respuesta |
|---|---|---|
| 4 | % de seguridad DevSecOps | **≈ 80 %** con esta lista de 15 controles: cumple 12 (SAST, DAST, secretos, dependencias, IaC, validación, authN/authZ, rate limiting, TLS, mínimo privilegio, observabilidad, logs sin PII) y falta o es parcial en 3 (**WAF**, **pentest externo**, **MFA**) |
| 5 | Controles OWASP que faltan | **WAF** (AWS WAF tiene costo; se usa throttling de API Gateway + rate limiting), **MFA**, **pentest manual**, **rotación automática de secretos**, **moderación del contenido de imágenes** (solo se valida tipo y tamaño) |
| 6 | ¿Nivel bancario/fintech? | **No.** Faltan MFA, WAF, pentest certificado, HSM/KMS dedicado para llaves, auditoría de accesos y cumplimiento (PCI DSS). Es adecuado para un MVP académico |
| 7 | Vulnerabilidades críticas | **Ninguna abierta** en los últimos runs de CodeQL, Semgrep, ZAP, Gitleaks y dependency-review del PR #80. Hallazgos de revisión resueltos: 4 de Rafa en #80 (S3, chat, borrado, carrera) |
| 8 | Herramientas DevSecOps en CI | Gitleaks, dependency-review, CodeQL, Semgrep, SonarCloud, OWASP ZAP, cfn-lint, Checkov, pruebas (6 suites), **Stryker** (mutación, nocturno), `branch-flow`, `pr-quality-gate` |
| 9 | Herramientas DevSecOps en CD | GitHub Actions `API Deploy` con **OIDC** (sin llaves), environment `production` restringido a `main`, SAM deploy, secretos desde SSM, humo posterior |

## 3. Endpoints y specs

| # | Pregunta | Respuesta |
|---|---|---|
| 10 | ¿Cuántos endpoints? | **69** en `develop` (+1 `POST /contact` en el PR #92). Todos tienen spec `NNN-…` en `VirGo-API/specs/` (112 carpetas, incluyen specs de infraestructura `9NN`) |
| 10b | Endpoints sin spec | **Ninguno** conocido. Comprobar: cruzar `[Http*]` de `src/VirGo.Api/Controllers` con `specs/` |
| — | Endpoints que la app usa y aún no existen | **Reseñas**: `GET /venues/{id}/reviews`, `POST /reviews`, `POST /reviews/{id}/reply` (specs `072`–`075`); `DELETE /providers/me/gigs/{id}` (spec `042`, pendiente de decisión) |

## 4. Agentes, skills y memoria

| # | Pregunta | Respuesta | Evidencia |
|---|---|---|---|
| 11 | Agentes de IA | **10**: 5 globales (`foundation-builder`, `readme-keeper`, `security-reviewer`, `slice-scaffolder`, `traceability-clerk`) + 5 del backend (`arquitecto`, `dev-dotnet`, `devops-aws`, `qa`, `seguridad`) | `.opencode/agents/`, `VirGo-API/.opencode/agents/` |
| 12 | Skills | **6**: 2 globales (`00-constitution`, `01-foundation`) + 4 del backend (`desplegar-aws`, `registrar-memoria`, `sdd-flujo`, `verificar-constitucion`) | `.opencode/skills/`, `VirGo-API/.opencode/skills/` |
| 13 | ¿Memoria? | **Sí:** `Memoria.md` (global), `VirGo-API/memoria.md` (bitácora por módulo) y `VirGo-API/memorias/` (AWS, despliegue, pruebas, Redis, seguridad) | — |
| 23 | MCP | `aws-docs` (activo), `mongodb` en **solo lectura** y `github` (desactivados por defecto, se activan con variables de entorno) | `VirGo-API/opencode.json` |

## 5. Pruebas

Corrida local del 2026-12-03 sobre `c2a5858` (Release):

| Suite | Resultado | Notas |
|---|---|---|
| Unitarias (`VirGo.UnitTests`) | **163/163** | Una prueba de tiempo falló 1 vez de 4 con la máquina cargada (inestable, no de lógica) |
| Integración (`VirGo.IntegrationTests`) | **291/294** (3 omitidas) | Las 3 omitidas (`RedisCacheTests`) requieren un Redis real y se omiten si no está la variable de conexión; no se ejecutaron en esta corrida |
| Seguridad (`VirGo.SecurityTests`) | **38/38** | 401/403, inyección de operadores, textos de 1500 caracteres |
| Contrato (`VirGo.ContractTests`) | **24/24** | Rutas y formato que consume la app |
| Base de datos (`VirGo.DatabaseTests`) | **101/101** | Esquemas, longitudes y documentos contra `db/schema` |
| Rendimiento (`VirGo.PerformanceTests`) | **3/3** | — |
| Mutación (Stryker) | Nocturno en CI | `api-mutation-nightly.yml` |
| Humo en producción (03/12) | **Pasa** | `$geoNear` (distancias 0.4 y 13.9 km), IA (ideas y asistente), registro, borrado definitivo (204 y luego 401) |

| # | Pregunta | Respuesta |
|---|---|---|
| 14–16 | ¿Unitarias, seguridad, integración? | **Sí**, ver tabla |
| 17 | Endpoints sin algún tipo de prueba | La seguridad se prueba por grupo (todas las rutas protegidas devuelven 401 en `InputSecurityTests`). Los endpoints nuevos de hoy (proveedores, chat, favoritos, avisos, fotos, IA, contacto) tienen **integración**, pero **no tienen pruebas propias en `VirGo.SecurityTests`**; su autorización se cubre en sus pruebas de integración (401/403/404) |
| 18 | Otras pruebas | Contrato, base de datos, rendimiento, mutación (Stryker), DAST (ZAP), humo en producción |

## 6. Datos, caché y optimización

| # | Pregunta | Respuesta |
|---|---|---|
| 20 | ¿Dónde se aplica caché? | Catálogo de salones (listado, detalle y salones del dueño) con versión de catálogo para invalidar; las búsquedas por cercanía **no** se cachean (privacidad) | 
| 21 | ¿Redis? | **Sí: Upstash Redis** (`IDistributedCache`), también para contadores de IA y contacto. Si falla, la API sigue funcionando |
| 22 | ¿Logout? | **Sí:** `POST /api/v1/auth/logout` revoca la sesión en el servidor |
| 24 | Bases de datos | **MongoDB Atlas** (NoSQL, documentos), 22 colecciones definidas en `db/schema/` |
| 25 | Optimización de BD | Índices compuestos y únicos, índice **2dsphere** para cercanía, índices **TTL** (sesiones, avisos, códigos), paginación con `skip/limit`, proyecciones, pool de conexiones acotado, validadores `$jsonSchema` |
| 32 | ¿JWT con Redis? | **No.** Los refresh tokens se guardan como *hash* en MongoDB (`sessions`) y se revocan al cerrar sesión o borrar la cuenta |
| 33 | Caching / Rate limiting / Middleware / Pagination / Indexing / JSON serializers / Payload compression | **Todos implementados** (middleware de errores Problem Details, `System.Text.Json`, compresión Brotli/Gzip, spec `102`; paginación, spec `103`) |

## 7. Pendientes reales

| Pendiente | Responsable |
|---|---|
| Reseñas (`072`–`075`) y `DELETE` de servicios (`042`, decisión) | Equipo |
| Desplegar `POST /contact` (PR #92) | Rafa (revisión) + despliegue |
| Validadores de 5 colecciones antiguas y paso de `warn` a `error` en las nuevas | Esau |
| WAF, MFA y pentest (fuera del costo $0) | Documentado como riesgo aceptado |
| Actualizar `docs/PRUEBAS.md` con estas cifras | Karasu |

## 8. Pruebas ejecutadas en otros equipos

Pruebas que el equipo reporta haber corrido fuera de este repositorio. **Evidencia por adjuntar** (captura o log en `auditorias/evidencias/`):

| Prueba | Quién | Fecha | Resultado reportado | Evidencia |
|---|---|---|---|---|
| | | | | Pendiente |
