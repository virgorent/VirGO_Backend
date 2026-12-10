# Verificación — 908 AWS WAF delante de la API

| ID | Criterio | Evidencia | Estado |
|---|---|---|---|
| CA-01 | La plantilla es válida | `cfn-lint infra/bootstrap.yaml infra/template.yaml` sin hallazgos; `sam validate --lint` válido | ✅ local |
| CA-02 | Checkov sin fallas | `checkov -d infra --config-file infra/.checkov.yaml`: 0 fallas | ✅ local |
| CA-03 | Sin `RequireOriginVerify` la API se comporta igual | `OriginVerifyDisabledTests` | ✅ |
| CA-04 | Con la bandera: sin encabezado o incorrecto → 403 problem+json con encabezados de seguridad; correcto → 200; `/health` exento | `OriginVerifyRequiredTests` | ✅ |
| CA-05 | Comparación exacta y parseo de `CloudFront-Viewer-Address` (IPv4, IPv6, inválidos) | `OriginVerifyParsingTests` | ✅ |
| CA-06 | El WAF tiene ≤ 5 reglas | `ApiWebAcl.Rules`: 4 | ✅ |
| CA-07 | `https://<ApiCloudFrontUrl>/health` responde 200 | Humo tras el paso 1 | ⏳ |
| CA-08 | La distribución está en el plan Free | Consola de CloudFront | ⏳ |
| CA-09 | `virgo-api-waf` asociado a la distribución | `aws wafv2 get-web-acl-for-resource` / consola | ⏳ |
| CA-10 | Costo $0 a las 24 h | Cost Explorer / Bills | ⏳ |
| CA-11 | La URL directa responde 403 tras el paso 7 | `curl` a `execute-api` | ⏳ |
