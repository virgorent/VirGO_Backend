# Memoria de Redis

**Actualizada:** 2026-11-29

- Caché *cache-aside* del catálogo: lista 30 s y detalle 60 s.
- Si Redis falla, se usa MongoDB.
- Sin `Redis:ConnectionString`, se usa caché en memoria.
- Sesiones y bloqueos siguen en MongoDB (ADR-36).
- **Proveedor:** Upstash gratis (`us-east-1`, TLS), elegido por Karasu el 2026-11-29 (ADR-34).
- **Invalidación:** editar o publicar un salón borra la versión del catálogo (`cache:venues:version`); todas las listas filtradas dejan de usarse (ADR-37).
- **Conexión:** SSM `/virgo/prod/Redis/ConnectionString` (SecureString). La API carga `/virgo/prod/` al arrancar; no se toca `template.yaml`.

## Pendiente

- Guardar la conexión en SSM (T9804). La base de Upstash ya existe y pasó CA-04 (2026-11-29).
- Medir comandos y costo una semana después de desplegar (T9807).
