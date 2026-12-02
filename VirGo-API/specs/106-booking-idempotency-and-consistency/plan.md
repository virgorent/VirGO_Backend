# Plan 106 — Idempotencia y consistencia de reservación

## Constitution Check
- Cumple API .NET/controller/capas; no cambios de schema ni DDL; specs atómico; entradas con límites; errores ProblemDetails; tests cinco tipos.
- Riesgo a resolver: MongoDB transaction support de ambiente. Antes de aprobación comprobar topology; no introducir dependencia externa. Usar persistencia condicional/compensación si transacción no está disponible.
- Reutiliza ruta y response actuales; no cambios a móvil salvo documentación header/códigos.

## Diseño de cambios
1. Definir canonical comparison de request persistible sin campo nuevo; validar límite 100 junto al controller y handler.
2. Implementar idempotencia atómica en repository con índice único existente; determinar respuesta 200 replay y 409 request mismatch.
3. Hacer transición de quote y alta de booking recuperable; proteger folio con `$inc`; job publication idempotente o tolerante a replay.
4. Asegurar ownership de event y quote antes de persistir; no tocar pagos ni política de cancelación.
5. Verificar comportamiento de availability existente: pending no reserva; confirmación se protege con índice unique venue/date; compensaciones pueden reintentarse.
6. Añadir integration/contract/security tests; validar esquema exportado sin regenerarlo como efecto colateral.

## Secuencia
Inspección de interfaces/repositories → tests unitarios → cambios Application/Infrastructure/Api solo dentro de spec → integración/concurrencia → OpenAPI contract → security/schema → review/CI. Dependencias: 010 y 031.

## Constitution Check final (gate)
Sin endpoint adicional, sin persistencia fuera catalog, sin dato sensible/log, DI respetada, API RFC9457, build sin nuevas warnings, pruebas con evidencia. No declarar deploy/closed sin smoke y memoria.
