# Plan — 065 POST /quotes/:id/expire

| Campo | Valor |
|---|---|
| Módulo | `065-post-quotes-id-expire` |
| Endpoint | Retirado; proceso interno cubierto por spec 905 |
| Versión | 1.0.0 |
| Estado | Retirado: sin endpoint HTTP |
| Fecha | 2026-11-05 |
| Grupo | Respuesta de cotizaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.8 |
| Consumido por Móvil | proceso interno |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| — | No hay endpoint HTTP | El worker `quotes.expire` procesa la expiración | — | — |

El worker del spec 905 maneja el vencimiento; las rutas HTTP no exponen esta operación.

## 2. Reglas

- La respuesta del propietario vence a los 15 días (`response.validUntil`, C7).

## 3. Datos

Campos vigentes en `VirGo-Database/src/catalog`. La columna «Máx. propuesto» depende de `VirGo-Database` `001` P-05.

### `quotes`

| Campo | Tipo | Req. | Máx. propuesto |
|---|---|---|---|
| `_id` | string | ✅ | — |
| `clientId` | string | ✅ | — |
| `clientName` | string | ✅ | 100 |
| `target` | object | ✅ | — |
| `eventId` | string | ➖ | — |
| `eventType` | string, enum: Boda, XV Años, Corporativo, Cumpleaños, Otro | ✅ | — |
| `eventDate` | string | ✅ | — |
| `guests` | int | ✅ | — |
| `requestedServices` | array | ➖ | — |
| `message` | string | ➖ | 2000 |
| `status` | string, enum: sent, answered, accepted, rejected, expired | ✅ | — |
| `response` | object | ➖ | — |
| `createdAt` | date | ✅ | — |
| `updatedAt` | date | ✅ | — |

## 4. Estrategia de pruebas

| Tipo | Casos |
|---|---|
| Unitarias | Reglas de la sección 2 |
| Integración | Éxito y cada error |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Autorización e inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
