# Spec — 908 AWS WAF delante de la API

| Campo | Valor |
|---|---|
| Módulo | `908-waf-api` |
| Versión | 0.1.0 |
| Estado | Aprobado por Karasu (2026-12-08) |
| Fecha | 2026-12-09 |
| Constitución | v1.3.0 (propuesta) |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

La API se publica en un **HTTP API** de API Gateway (`900`). AWS WAF no se puede asociar a un HTTP API, así que hoy no hay firewall de aplicación delante de la API: es el control «WAF» que falta en `auditorias/backend.md`. Este spec publica la API **también** a través de CloudFront y le adjunta un Web ACL de AWS WAF, **sin costo** para la cuenta: la distribución se suscribe al plan **Free de tarifa fija** de CloudFront, que incluye WAF.

## 2. Historias

| ID | Historia |
|---|---|
| HT-01 | Como **responsable de la plataforma**, quiero que las peticiones maliciosas comunes (OWASP, entradas conocidas como Log4Shell, IPs con mala reputación, inundaciones desde una IP) se bloqueen antes de llegar a la API. |
| HT-02 | Como **responsable de la plataforma**, quiero que esto no genere ningún cargo. |
| HT-03 | Como **usuario de la app**, quiero que la app siga funcionando durante el cambio. |

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | `ApiDistribution` (CloudFront): origen = dominio `execute-api` del HTTP API, solo HTTPS con TLS 1.2, todos los métodos, HTTP → HTTPS, compresión, `PriceClass_100`, certificado por defecto `*.cloudfront.net`. |
| RF-02 | Sin caché real: política `virgo-api-no-cache` con TTL 0 (máximo 1 s) y `Authorization` en la llave, para que CloudFront lo reenvíe en todos los métodos y nunca comparta respuestas entre usuarios. |
| RF-03 | Política de origen `virgo-api-origin` con la lista explícita de encabezados que la API lee (`Content-Type`, `Accept`, `Accept-Language`, `User-Agent`, `Idempotency-Key`, `X-Correlation-Id`, `Origin`, `Access-Control-Request-*`) y `CloudFront-Viewer-Address`. No se reenvía `Host`. |
| RF-04 | Web ACL `virgo-api-waf` (alcance `CLOUDFRONT`) con **4 reglas** (el plan Free admite 5): límite por IP (1 000 peticiones / 5 min → bloqueo), `AWSManagedRulesCommonRuleSet`, `AWSManagedRulesKnownBadInputsRuleSet`, `AWSManagedRulesAmazonIpReputationList`. Acción por defecto: permitir. |
| RF-05 | En `CommonRuleSet`, `SizeRestrictions_BODY` (cuerpo > 8 KB) queda en **Count**: el historial del asistente (`906`) y los textos de salones pueden pasar de 8 KB. Las fotos no pasan por la API (van directo a S3, `904`). |
| RF-06 | El Web ACL y su asociación dependen del parámetro `EnableWaf` (por defecto `false`; en el deploy, variable de GitHub `ENABLE_WAF`). Así el WAF nunca existe en pago por uso: se activa solo cuando la distribución ya está en el plan Free. |
| RF-07 | CloudFront agrega `X-Origin-Verify` con un secreto leído de SSM (`/virgo/prod/Security/OriginVerifySecret`). La API lo compara en tiempo constante. Si coincide, toma la IP del cliente de `CloudFront-Viewer-Address` (el *rate limiting* de la API sigue siendo por cliente). El encabezado se elimina antes de llegar a controladores y logs. |
| RF-08 | Con `Security:RequireOriginVerify = true` la API responde **403** `application/problem+json` a lo que no traiga el secreto (excepto `/health`). Por defecto es `false`, para que la app actual, que usa la URL directa, siga funcionando. Si es `true` y falta el secreto, la API no arranca. |
| RF-09 | Salida `ApiCloudFrontUrl` del stack. |

## 4. Requerimientos no funcionales

| ID | Requerimiento |
|---|---|
| RNF-01 | **Costo $0.** Ver §6. |
| RNF-02 | Mínimo privilegio: `virgo-cfn-exec` solo puede crear el Web ACL `virgo-api-waf`, políticas de CloudFront de la cuenta y leer el parámetro del secreto; el rol de GitHub solo puede leer ese parámetro (para resolver la referencia dinámica). |
| RNF-03 | El secreto nunca se escribe en el repositorio, en logs ni en el chat. |
| RNF-04 | `cfn-lint`, `sam validate --lint` y Checkov en verde. |

## 5. Fuera de alcance

- Cambiar la URL base de la app (va en la versión 0.3.4 de VirGO_Movil, ver §7).
- Dominio propio, Route 53, Shield Advanced, Firewall Manager, Bot Control, CAPTCHA, respuestas personalizadas, Lambda@Edge, CloudFront Functions, registros de WAF o de CloudFront.

## 6. Costos

Con la distribución suscrita al **plan Free de tarifa fija** de CloudFront el costo es **US$0 al mes, sin cargos por excedente** (si se pasa del límite del plan, CloudFront limita el servicio en lugar de cobrar). El plan incluye AWS WAF con hasta 5 reglas (grupos administrados incluidos y una regla por IP) e inspección de cuerpo de 16 KB. Fuente: [CloudFront flat-rate pricing plans](https://docs.aws.amazon.com/AmazonCloudFront/latest/DeveloperGuide/flat-rate-pricing-plan.html).

Mientras la distribución está en pago por uso (paso 2 de §7, minutos) solo existe CloudFront, cubierto por la capa siempre gratuita (1 TB y 10 M peticiones al mes). El WAF **no** se crea hasta el paso 4.

**Cosas que SÍ costarían y que no usamos:** WAF en pago por uso (US$5/mes por Web ACL + US$1/mes por regla + US$0.60 por millón de peticiones), más de 5 reglas, Bot Control, CAPTCHA/Challenge, respuestas personalizadas, Lambda@Edge, CloudFront Functions, registros de WAF (CloudWatch Logs, S3 o Firehose), logs estándar de CloudFront a S3, métricas de CloudWatch adicionales a las que WAF publica por defecto, Route 53, Shield Advanced, Firewall Manager.

**Alerta:** el presupuesto existente `virgo-1usd` (AWS Budgets, US$1/mes) avisa por correo si aparece cualquier cargo. Revisar **Cost Explorer** y **Billing → Bills** 24 h después de cada paso de §7: CloudFront y WAF deben aparecer en US$0.

## 7. Despliegue por etapas

| Paso | Quién | Qué |
|---|---|---|
| 0 | Karasu | Crear el secreto en SSM y actualizar el stack `virgo-bootstrap` (permisos). Comandos en [plan.md](plan.md#comandos-para-karasu). |
| 1 | Equipo | Fusionar este PR por `develop → release → main` y lanzar `API Deploy` con `ENABLE_WAF` sin definir (`false`). Se crea solo la distribución. Probar `https://<ApiCloudFrontUrl>/health`. |
| 2 | Karasu | Consola de AWS → **CloudFront** → **Distributions** → la distribución con comentario «VirGo API behind AWS WAF (908)» → sección/pestaña **Pricing plan** (o **Pricing plan manager** en el menú izquierdo) → **Choose plan** → **Free** → confirmar la suscripción. Los nombres exactos de los botones pueden variar; seguir la guía oficial citada en §6. |
| 3 | Karasu | Si la consola, al suscribir, crea o pide un Web ACL propio, anotar su nombre y avisar antes del paso 4 (ver riesgo R-01). |
| 4 | Karasu / equipo | GitHub → VirGO_Backend → Settings → Environments → `production` → variable `ENABLE_WAF = true`; lanzar `API Deploy`. Se crea `virgo-api-waf` y se asocia a la distribución. |
| 5 | Karasu | 24 h después: Cost Explorer y Bills en US$0 para CloudFront y WAF. |
| 6 | Cesar | App 0.3.4: URL base = `ApiCloudFrontUrl`. Revisar el *certificate pinning*: `*.cloudfront.net` usa una cadena distinta a `execute-api`; fijar los certificados raíz de Amazon (Amazon Root CA 1–4) y probar en un teléfono antes de publicar. |
| 7 | Karasu | Cuando la 0.3.4 sea la única versión activa: crear `/virgo/prod/Security/RequireOriginVerify = true` (String). Toma efecto en el siguiente arranque en frío de la Lambda (o con un nuevo `API Deploy`). Desde ahí la URL directa de API Gateway responde 403. |

## 8. Riesgos y preguntas

| ID | Riesgo / pregunta | Mitigación |
|---|---|---|
| R-01 | El plan Free podría administrar su propio Web ACL o no permitir que CloudFormation cambie la asociación. | Paso 3: verificar en consola. Si es así, dejar `EnableWaf=false` y configurar en el Web ACL del plan las mismas 4 reglas; documentarlo en `check.md`. |
| R-02 | El plan Free limita peticiones/transferencia mensuales. | Sin excedentes ni cargos; la API tiene poco tráfico. Revisar uso en la consola del plan. |
| R-03 | El secreto va como String en SSM, no SecureString. | CloudFormation solo admite `{{resolve:ssm-secure}}` en algunos recursos y CloudFront no es uno; el valor además queda visible en la configuración de la distribución. Solo prueba el origen, no protege datos, y su lectura está limitada por IAM. Secrets Manager costaría US$0.40/mes. |
| R-04 | Hasta el paso 7 la URL directa sigue abierta y sin WAF. | Es intencional para no romper la app publicada; el paso 7 la cierra. |
