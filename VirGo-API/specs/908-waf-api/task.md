# Tareas — 908 AWS WAF delante de la API

| ID | Tarea | Estado |
|---|---|---|
| T-01 | `ApiDistribution`, `ApiCachePolicy`, `ApiOriginRequestPolicy`, salida `ApiCloudFrontUrl` | Hecho |
| T-02 | `ApiWebAcl` con 4 reglas, condicionado a `EnableWaf` | Hecho |
| T-03 | `ENABLE_WAF` en `api-deploy.yml` | Hecho |
| T-04 | Permisos en `bootstrap.yaml` | Hecho |
| T-05 | `OriginVerifyMiddleware` + `OriginVerifyOptions` + validación al arrancar | Hecho |
| T-06 | Pruebas de seguridad (sin flag, sin encabezado, encabezado incorrecto, correcto, `/health`, parseo de IP) | Hecho |
| T-07 | Paso 0: secreto en SSM y stack `virgo-bootstrap` | Pendiente (Karasu) |
| T-08 | Paso 1: deploy sin WAF y humo por CloudFront | Pendiente |
| T-09 | Paso 2–3: suscripción al plan Free | Pendiente (Karasu) |
| T-10 | Paso 4: `ENABLE_WAF=true` y deploy | Pendiente |
| T-11 | Paso 5: costos en $0 tras 24 h | Pendiente (Karasu) |
| T-12 | Paso 6: app 0.3.4 con la URL de CloudFront y *pinning* revisado | Pendiente (Cesar) |
| T-13 | Paso 7: `RequireOriginVerify=true` | Pendiente (Karasu) |
| T-14 | Actualizar `auditorias/backend.md`: control WAF cumplido con evidencia | Pendiente (tras T-10) |
