# Tareas — 098 Caché distribuida con Redis

| Campo | Valor |
|---|---|
| Módulo | `098-cache-redis` |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T9801 | `ICacheService` y `DistributedCacheService` con fallo abierto | — | `dev-dotnet` | Pruebas unitarias | ✅ |
| T9802 | `CachedVenueRepository` y registro en DI | T9801 | `dev-dotnet` | Pruebas unitarias | ✅ |
| T9803 | 🧑 Crear la base gratuita en Upstash (`us-east-1`, TLS) | P-01 ✅ | Karasu | Conexión por TLS (PING OK) | ✅ |
| T9804 | 🧑 Guardar la conexión en SSM `/virgo/prod/Redis/ConnectionString` (SecureString); no requiere cambiar `template.yaml` | T9803 | Karasu + Claude | Parámetro versión 1 con `alias/aws/ssm` (2026-11-29); la Lambda lo toma en su siguiente arranque en frío o despliegue | ✅ |
| T9805 | Prueba de integración con Redis real (`RedisCacheTests`, se activa con `VIRGO_TEST_REDIS`) | T9802 | `qa` | 3/3 contra Upstash | ✅ |
| T9806 | Invalidación por versión del catálogo al editar o publicar un salón (ADR-37) | T9802 | `dev-dotnet` | 4 pruebas unitarias nuevas | ✅ |
| T9807 | Desplegar y medir comandos y costo durante una semana | T9804 | Esau | CA-05 y P-02 | ⏳ |
