# Plan — 908 AWS WAF delante de la API

Spec: [spec.md](spec.md)

## Diseño

```
App ──HTTPS──▶ CloudFront (ApiDistribution) ──[AWS WAF virgo-api-waf]──▶ API Gateway HTTP API ──▶ Lambda (VirGo.Api)
                  + X-Origin-Verify (SSM)                                       OriginVerifyMiddleware
                  + CloudFront-Viewer-Address                                    (403 si falta, con flag)
```

| Pieza | Archivo |
|---|---|
| Parámetro `EnableWaf`, condición `WafEnabled`, `ApiWebAcl`, `ApiCachePolicy`, `ApiOriginRequestPolicy`, `ApiDistribution`, salida `ApiCloudFrontUrl` | `infra/template.yaml` |
| Permisos de `virgo-cfn-exec` (políticas de CloudFront, Web ACL `virgo-api-waf`, leer el secreto) y del rol de GitHub (leer el secreto) | `infra/bootstrap.yaml` |
| `ENABLE_WAF` → `EnableWaf` | `.github/workflows/api-deploy.yml` |
| `OriginVerifyOptions` (`Security:RequireOriginVerify`, `Security:OriginVerifySecret`) | `src/VirGo.Api/Security/OriginVerifyOptions.cs` |
| `OriginVerifyMiddleware`, antes del *rate limiter* y después de los encabezados de seguridad | `src/VirGo.Api/Middleware/OriginVerifyMiddleware.cs`, `Program.cs` |
| Pruebas | `tests/VirGo.SecurityTests/OriginVerifyTests.cs` |

## Decisiones

- **Por qué CloudFront y no REST API:** WAF se asocia a REST API, ALB, CloudFront, AppSync o Cognito, no a HTTP API. Migrar a REST API cambia el modelo de costos y el *hosting*; CloudFront con el plan Free cuesta $0 e incluye WAF.
- **Caché:** `Managed-CachingDisabled` no permite agregar encabezados a la llave; para garantizar que `Authorization` llegue al origen en todos los métodos se usa una política propia con TTL 0/0/1 s y `Authorization` en la llave.
- **IP del cliente:** detrás de CloudFront, la IP de origen que ve API Gateway es la del nodo de CloudFront. La API solo confía en `CloudFront-Viewer-Address` cuando el secreto coincide, así nadie puede falsificar su IP desde la URL directa.
- **Activación en dos tiempos:** `EnableWaf` evita horas de WAF en pago por uso; `RequireOriginVerify` evita romper la app publicada.

## Comandos para Karasu

Paso 0 · Crear el secreto (PowerShell). Genera un valor aleatorio de 64 caracteres y lo guarda sin mostrarlo:

```powershell
$b = [byte[]]::new(48); [System.Security.Cryptography.RandomNumberGenerator]::Fill($b)
$v = [Convert]::ToBase64String($b).Replace('+','A').Replace('/','B').Replace('=','')
aws ssm put-parameter --name /virgo/prod/Security/OriginVerifySecret --type String --value $v --overwrite | Out-Null
Remove-Variable v, b
aws ssm describe-parameters --parameter-filters "Key=Name,Values=/virgo/prod/Security/OriginVerifySecret" --query "Parameters[].[Name,Type,Version]" --output text
```

Paso 0 · Actualizar los permisos (desde la raíz del repo, con la rama ya en `main`). Primero se revisa el cambio y luego se aplica:

```powershell
aws cloudformation deploy --stack-name virgo-bootstrap --template-file VirGo-API/infra/bootstrap.yaml --capabilities CAPABILITY_NAMED_IAM --no-execute-changeset
# Revisar el change set que imprime (solo deben cambiar las políticas de virgo-cfn-exec y virgo-github-deploy) y aplicarlo:
aws cloudformation deploy --stack-name virgo-bootstrap --template-file VirGo-API/infra/bootstrap.yaml --capabilities CAPABILITY_NAMED_IAM
```

Paso 7 · Exigir CloudFront:

```powershell
aws ssm put-parameter --name /virgo/prod/Security/RequireOriginVerify --type String --value true --overwrite
```
