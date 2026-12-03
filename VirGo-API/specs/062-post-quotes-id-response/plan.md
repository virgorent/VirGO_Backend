# Plan — 062 POST /quotes/:id/response

| Campo | Valor |
|---|---|
| Módulo | `062-post-quotes-id-response` |
| Endpoint | `POST /api/v1/quotes/:id/response` |
| Versión | 1.0.0 |
| Estado | Borrador |
| Fecha | 2026-11-05 |
| Grupo | Respuesta de cotizaciones |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.8 |
| Consumido por Móvil | `024-propietario-solicitudes`, `028-proveedor-solicitudes` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `POST` | `/api/v1/quotes/:id/response` | Sí | 200 | 400, 401, 404, 409 |

Contrato y formulario vigentes de PR #54 (`AnswerSection`/`QuoteAnswerRequestDto`): `{ "total": number, "deposit": number?, "message": string? }`; no capturan partidas ni `validUntil`. El esquema y 109 requieren `items` y `validUntil`, por lo que 109 no es compatible en request ni UI. Recomendada migración coordinada de pantalla/DTO; alternativamente conservar 062 scalar y bloquear 109. No aceptar el total del cliente como autoridad, ni sintetizar partidas/expiración sin decisión de Producto. Los errores siguen el Art. IV.3 (Problem Details).

## 2. Reglas

- Solo el destino responde y solo el cliente acepta o rechaza.
- Un estado incompatible responde 409.
- No desplegar el contrato de partidas del spec 109 hasta resolver P-01 y coordinar el DTO móvil.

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
| Seguridad | Autorización, longitud (límite, límite + 1 y 1500 caracteres) e inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
