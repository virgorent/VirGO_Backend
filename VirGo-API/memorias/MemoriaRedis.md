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

- La conexión ya está en SSM (T9804, 2026-11-29; versión 2, con credencial de escritura). La versión 1 era de solo lectura (`default_ro`). Credenciales de Upstash rotadas ese día: la contraseña anterior quedó expuesta en el chat y ya no funciona.
- Confirmar en el panel de Upstash que llegan comandos después del siguiente arranque o despliegue de la API.
- Medir comandos y costo una semana después de desplegar (T9807).
