# Auditoría previa — Backend (VirGO_Backend)

| Campo | Valor |
|---|---|
| Base | Prompts de evaluación v2 (18/11/2026), sección 1 |
| Código auditado | `develop` en `39f4f33` (refresh #107, push #104, eliminar salones #106); lo mismo está en `main` y desplegado con `API Deploy` |
| Fecha | 2026-12-08 (actualizada; primera versión 2026-12-03) |
| Elaboró | Karasu + Claude |

> **Nota para quien audite (opencode u otra herramienta):** cada fila indica la evidencia y cómo comprobarla. Los conteos de pruebas son de la corrida local del 2026-12-08 sobre `f6b6060` (`main`) y del CI de los PRs fusionados (todos los checks en verde). Si el último run de `API CI` en `develop` sigue en verde, puedes citarlo en vez de repetir las suites. Lo marcado como **No** o **Parcial** está pendiente de verdad.

## 1. Infraestructura y despliegue

| # | Pregunta | Respuesta | Evidencia |
|---|---|---|---|
| 1 | Nube | **AWS** (cuenta `us-east-1`) | `VirGo-API/infra/template.yaml` |
| 2 | ¿Se despliega en la nube? | **Sí.** API .NET 10 en **AWS Lambda** detrás de **API Gateway HTTP**: `https://rcof55a3c9.execute-api.us-east-1.amazonaws.com` | Workflow `API Deploy` en verde sobre `main` (run 47984491731); `GET /health` → 200 |
| 3 | Servicios externos fuera de la nube principal | **MongoDB Atlas** (base de datos), **Upstash Redis** (caché y contadores), **Gmail SMTP** (correos), **Google Gemini API** (asistente con IA; la carpeta del spec se llama `906-ia-bedrock` por historia, pero Bedrock está **apagado**; se quitan correos, teléfonos y tarjetas antes de enviar) | `memoria.md`; parámetros SSM `/virgo/prod/*`; `src/VirGo.Infrastructure/Ai/GeminiTextGenerator.cs` |
| 19 | Instancias de despliegue | **1 función Lambda** para la API + **1 función Lambda** worker (cola SQS). Escala automática; sin servidores fijos | `template.yaml` |
| 26 | ¿Load Balancer? | **No hay ALB/ELB.** API Gateway reparte las peticiones a Lambda | `template.yaml` |
| 27 | IaC | **Sí: AWS SAM / CloudFormation**, validado en CI con cfn-lint y Checkov | `infra/template.yaml`, `infra/.checkov.yaml`, job `api-iac` |
| 28 | ¿SSL/TLS? | **Sí.** HTTPS en API Gateway y en CloudFront; la app fija certificados | `curl -sI <url>/health` |
| 29 | Arquitectura | **Monolito modular con API REST** (Clean Architecture: Api → Application → Domain, Infrastructure) + worker de colas. No es microservicios | `VirGo-API/src/` |
| 30 | ¿Imágenes en CDN? | **Sí: Amazon CloudFront.** El teléfono **sube** con URL prefirmada a `pending/` (tamaño firmado); al confirmar, la API revisa los bytes (JPG/PNG ≤ 5 MB) y la pasa a `uploads/`. Las fotos se **sirven** por la distribución `MediaDistribution` (bucket privado con Origin Access Control). Hay otra distribución aparte para la landing | `infra/template.yaml:269` (`MediaDistribution`) y `:57` (`Media__BaseUrl`); `src/VirGo.Application/Media/Uploads.cs` |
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
| Rate limiting | Límite global por IP + límites propios (IA 20/día por persona; contacto 5/h por IP y 3/h por correo) | `Program.cs`; specs `906`, `096` |
| Cabeceras / transporte | HTTPS obligatorio, compresión, CORS cerrado (app nativa) | `Program.cs` |
| Mínimo privilegio | Rol de Lambda acotado (S3 solo `pending/*` y `uploads/*`, SQS de su cola, SSM de su prefijo); despliegue por **OIDC** sin llaves largas | `template.yaml`, `api-deploy.yml` |
| Privacidad | Borrado definitivo de cuenta (spec `018`), incluidas sus fotos en S3 (#99); datos anonimizados para la otra parte; sin PII en logs | `MongoAccountEraser.cs` |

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
| 10 | ¿Cuántos endpoints? | **78** acciones HTTP en **17** controladores (`[Http*]` en `src/VirGo.Api/Controllers`), más `/health`. Todos en producción y con spec `NNN-…` en `VirGo-API/specs/` |
| 10b | Endpoints sin spec | **Ninguno** conocido. Comprobar: cruzar `[Http*]` de `src/VirGo.Api/Controllers` con `specs/` |
| — | Endpoints que la app usa y aún no existen | **Ninguno.** Reseñas (`072`–`075`, #98) y contacto (`096`, #92) ya están en producción. Solo `DELETE /providers/me/gigs/{id}` (spec `042`) sigue sin implementar por decisión pendiente |

## 4. Agentes, skills y memoria

| # | Pregunta | Respuesta | Evidencia |
|---|---|---|---|
| 11 | Agentes de IA | **10**: 5 globales (`foundation-builder`, `readme-keeper`, `security-reviewer`, `slice-scaffolder`, `traceability-clerk`) + 5 del backend (`arquitecto`, `dev-dotnet`, `devops-aws`, `qa`, `seguridad`) | `.opencode/agents/`, `VirGo-API/.opencode/agents/` |
| 12 | Skills | **6**: 2 globales (`00-constitution`, `01-foundation`) + 4 del backend (`desplegar-aws`, `registrar-memoria`, `sdd-flujo`, `verificar-constitucion`) | `.opencode/skills/`, `VirGo-API/.opencode/skills/` |
| 13 | ¿Memoria? | **Sí:** `Memoria.md` (global), `VirGo-API/memoria.md` (bitácora por módulo) y `VirGo-API/memorias/` (AWS, despliegue, pruebas, Redis, seguridad) | — |
| 23 | MCP | `aws-docs` (activo), `mongodb` en **solo lectura** y `github` (desactivados por defecto, se activan con variables de entorno) | `VirGo-API/opencode.json` |

## 5. Pruebas

Corrida local del 2026-12-08 sobre `39f4f33` (`develop`, Release). **Son casos ejecutados**: un conteo de atributos `[Fact]`/`[Theory]` da menos porque cada `[Theory]` corre varios casos:

| Suite | Resultado | Notas |
|---|---|---|
| Unitarias (`VirGo.UnitTests`) | **178/178** | Casos ejecutados (las `[Theory]` cuentan cada caso). Una prueba de tiempo puede fallar con la máquina muy cargada |
| Integración (`VirGo.IntegrationTests`) | **333/336** (3 omitidas) | Las 3 omitidas (`RedisCacheTests`) requieren Redis real; en CI corren contra Redis efímero (#105) |
| Seguridad (`VirGo.SecurityTests`) | **38/38** | 401/403, inyección de operadores, textos de 1500 caracteres |
| Contrato (`VirGo.ContractTests`) | **32/32** | Rutas y formato que consume la app |
| Base de datos (`VirGo.DatabaseTests`) | **106/110** (4 omitidas) | Esquemas, longitudes y documentos contra `db/schema`. Las omitidas usan MongoDB réplica real y corren en CI (#100) |
| Rendimiento (`VirGo.PerformanceTests`) | **3/3** | — |
| Mutación (Stryker) | Nocturno en CI | `api-mutation-nightly.yml` |
| Humo en producción | **Pasa** | 03/12: `$geoNear` (distancias 0.4 y 13.9 km), IA (ideas y asistente), registro, borrado definitivo (204 y luego 401). 08/12: reseñas `GET /venues/{id}/reviews` → 200 y `POST /contact` → 400 por campo (endpoint activo) |

| # | Pregunta | Respuesta |
|---|---|---|
| 14–16 | ¿Unitarias, seguridad, integración? | **Sí**, ver tabla |
| 17 | Endpoints sin algún tipo de prueba | La seguridad se prueba por grupo (todas las rutas protegidas devuelven 401 en `InputSecurityTests`). Los endpoints nuevos (proveedores, chat, favoritos, avisos, fotos, IA, contacto, reseñas) tienen **integración**, pero **no tienen pruebas propias en `VirGo.SecurityTests`**; su autorización se cubre en sus pruebas de integración (401/403/404) |
| 18 | Otras pruebas | Contrato, base de datos, rendimiento, mutación (Stryker), DAST (ZAP), humo en producción |

## 6. Datos, caché y optimización

| # | Pregunta | Respuesta |
|---|---|---|
| 20 | ¿Dónde se aplica caché? | Catálogo de salones (listado, detalle y salones del dueño) con versión de catálogo para invalidar; las búsquedas por cercanía **no** se cachean (privacidad) | 
| 21 | ¿Redis? | **Sí: Upstash Redis en producción** (`IDistributedCache`), también para contadores de IA y contacto. La conexión **no** está en `template.yaml`: llega desde SSM `/virgo/prod/Redis/ConnectionString`, que la API carga al arrancar (`Aws__ParameterPrefix: /virgo/prod/` en `template.yaml:26` → `AddSystemsManager` en `Program.cs:23-26` → `Redis:ConnectionString` → `AddStackExchangeRedisCache` en `DependencyInjection.cs:340-353`). Sin esa variable (local y pruebas) usa caché en memoria. Llaves verificadas en Upstash el 03/12. Si Redis falla, la API sigue funcionando |
| 22 | ¿Logout? | **Sí:** `POST /api/v1/auth/logout` revoca la sesión en el servidor |
| 24 | Bases de datos | **MongoDB Atlas** (NoSQL, documentos), **23** colecciones definidas en `db/schema/` (incluye `devices` para push) |
| 25 | Optimización de BD | Índices compuestos y únicos, índice **2dsphere** para cercanía, índices **TTL** (sesiones, avisos, códigos), paginación con `skip/limit`, proyecciones, pool de conexiones acotado, validadores `$jsonSchema` |
| 32 | ¿JWT con Redis? | **No.** Access token JWT de 15 min; refresh token como *hash* en MongoDB (`sessions`) con **rotación en cada uso** y **revocación de la sesión si se reutiliza un token** (`POST /api/v1/auth/refresh`, spec `013`, #107); también se revoca al cerrar sesión o borrar la cuenta |
| 33 | Caching / Rate limiting / Middleware / Pagination / Indexing / JSON serializers / Payload compression | **Todos implementados** (middleware de errores Problem Details, `System.Text.Json`, compresión Brotli/Gzip, spec `102`; paginación, spec `103`) |

## 7. Pendientes reales

| Pendiente | Responsable |
|---|---|
| `DELETE` de servicios (`042`, decisión) | Equipo |
| ✅ Hecho (08/12): push (`105`, #104), renovar sesión (`013`, #107) y eliminar/pausar salones (`030`, #106) desplegados; colección `devices` creada. Probado en producción: refresh rota el token y revoca la sesión si se reutiliza; `/devices` registra y borra | — |
| Validadores de 5 colecciones antiguas y paso de `warn` a `error` en las nuevas | Esau |
| WAF, MFA y pentest (fuera del costo $0) | Documentado como riesgo aceptado |
| Actualizar `docs/PRUEBAS.md` con estas cifras | Karasu |

## 8. Pruebas ejecutadas en otros equipos

Pruebas que el equipo reporta haber corrido fuera de este repositorio. **Evidencia por adjuntar** (captura o log en `auditorias/evidencias/`):

| Prueba | Quién | Fecha | Resultado reportado | Evidencia |
|---|---|---|---|---|
| | | | | Pendiente |
