# Plan — 102 Compresión de respuestas

| Campo | Valor |
|---|---|
| Módulo | `102-compresion-respuestas` |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Resumen técnico

Middleware `ResponseCompression` de ASP.NET Core con Brotli y Gzip, registrado en `Program.cs` mediante `UseWhen`, para que no corra en `/api/v1/auth`.

## 2. Decisiones técnicas (ADR)

| ADR | Decisión | Alternativas descartadas | Motivo |
|---|---|---|---|
| ADR-102-1 | `UseResponseCompression` dentro de `UseWhen(!/api/v1/auth)` | Comprimir todo; filtrar por tipo de contenido | El tipo de contenido no distingue respuestas con tokens; la ruta sí (BREACH, RNF-01) |
| ADR-102-2 | `EnableForHttps = true` con la exclusión anterior | Dejarlo apagado (ASP.NET lo apaga por defecto en HTTPS) | Toda la API va por HTTPS; apagado no comprimiría nada |
| ADR-102-3 | Nivel `Fastest` | `Optimal` | Ahorra CPU de Lambda; la diferencia de tamaño en JSON pequeño es mínima |
| ADR-102-4 | Se registra después de `CorrelationIdMiddleware` y `SecurityHeadersMiddleware` y antes de `UseExceptionHandler` | Al final | Así también se comprimen los errores `problem+json` (CA-05) |

## 3. Archivos

| Archivo | Cambio |
|---|---|
| `src/VirGo.Api/Program.cs` | `AddResponseCompression`, niveles y `UseWhen` |
| `tests/VirGo.IntegrationTests/CompressionTests.cs` | CA-01 a CA-05 |
| `tests/smoke/smoke.sh` | CA-06: catálogo comprimido en producción |

## 4. Riesgos

| Riesgo | Mitigación |
|---|---|
| Una ruta nueva con secretos queda comprimida | Regla en este plan: toda respuesta con tokens vive bajo `/api/v1/auth`; revisar en cada spec nuevo |
| API Gateway corrompe el cuerpo binario | RNF-03 y la prueba de humo CA-06 |
