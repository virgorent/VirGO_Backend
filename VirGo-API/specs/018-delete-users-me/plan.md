# Plan — 018 DELETE /users/me

| Campo | Valor |
|---|---|
| Módulo | `018-delete-users-me` |
| Endpoint | `DELETE /api/v1/users/me` |
| Versión | 1.1.0 |
| Estado | Propuesto: borrado definitivo. Implementación pedida por Karasu (2026-12-02); falta aprobar las reglas de la sección 2 |
| Fecha | 2026-12-02 |
| Grupo | Perfil de usuario |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.3 |
| Consumido por Móvil | `021-favoritos-perfil` |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contrato

| Método | Ruta | Auth | Éxito | Errores |
|---|---|---|---|---|
| `DELETE` | `/api/v1/users/me` | Sí | 204 | 401, 409, 429, 500 |

El cuerpo exacto se toma de `API-HANDOFF.md` §9.3. Los errores siguen el Art. IV.3 (Problem Details), no el formato propuesto en ese documento.

## 2. Diseño

- `DeleteAccountHandler` (Application): busca al usuario, revisa reservas activas y llama a `IAccountEraser`.
- `MongoAccountEraser` (Infrastructure): reúne los ids de salones, proveedor, eventos, cotizaciones y chats; luego, en una transacción, vence y anonimiza cotizaciones y reservas, borra los datos propios y al final el usuario. Después invalida el caché del catálogo.
- `InMemoryAccountEraser`: las mismas reglas sobre los repositorios en memoria.
- Se quitó `IUserRepository.AnonymizeAsync`, que ya no se usa.
- El id de reemplazo es un UUID nuevo por cada borrado: conserva los índices únicos sin permitir ligar los registros a la persona.

## 3. Datos

Campos vigentes en `VirGo-Database/src/catalog`. La columna «Máx. propuesto» depende de `VirGo-Database` `001` P-05.

### `users`

| Campo | Tipo | Req. | Máx. propuesto |
|---|---|---|---|
| `_id` | string | ✅ | — |
| `name` | string | ✅ | 100 |
| `email` | string | ✅ | 150 |
| `passwordHash` | string | ✅ | 255 |
| `role` | string, enum: client, owner, provider | ✅ | — |
| `phone` | string | ✅ | 16 |
| `providerId` | string | ➖ | — |
| `isVerified` | bool | ✅ | — |
| `createdAt` | date | ✅ | — |
| `updatedAt` | date | ✅ | — |

La operación no cambia el schema de MongoDB; usa campos existentes y elimina referencias opcionales de proveedor, ubicación y preferencias.

## 4. Estrategia de pruebas

| Tipo | Casos |
|---|---|
| Unitarias | Reglas de la sección 2 |
| Integración | Éxito y cada error |
| Repositorio | Testcontainers con los validadores reales (`010`) |
| Seguridad | Autorización e inyección de operadores |
| Mutación | Stryker sobre el caso de uso |
| Humo | Un caso por HTTPS tras el despliegue |
