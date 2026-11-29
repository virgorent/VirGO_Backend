# Plan — 103 Paginación de listados

| Campo | Valor |
|---|---|
| Módulo | `103-paginacion-listados` |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Resumen técnico

`PageRequest` y `PagedList<T>` viven en `VirGo.Application.Common`. Los repositorios reciben un `PageRequest` opcional y devuelven hasta `pageSize + 1` elementos; el controlador arma `PagedList`, que recorta al tamaño pedido y calcula `hasMore`. `PageQuery` en la API valida los parámetros y arma el bloque `page` de la respuesta.

## 2. Decisiones técnicas (ADR)

| ADR | Decisión | Alternativas descartadas | Motivo |
|---|---|---|---|
| ADR-103-1 | Paginación por número de página (`Skip`/`Limit`) | Cursor (`after=<id>`) | Las listas del curso son cortas y la app ya muestra pantallas por página; el cursor es mejor para millones de filas, que aquí no hay. El tope de `page` acota el costo del `Skip` |
| ADR-103-2 | Pedir `pageSize + 1` para calcular `hasMore` | Contar con `CountDocuments` | Evita una segunda consulta por petición |
| ADR-103-3 | `pageSize` por defecto 100 | 20 | Con 100 la app actual recibe exactamente lo mismo que hoy (RF-04); puede pedir páginas más chicas cuando las use |
| ADR-103-4 | Orden estable con `_id` como desempate | Orden natural de MongoDB | Sin orden estable, `Skip` puede repetir o saltar documentos entre páginas |
| ADR-103-5 | `PageRequest` opcional en los repositorios (`null` = primera página de 100) | Parámetro obligatorio | Los demás usos internos no cambian |

## 3. Archivos

| Archivo | Cambio |
|---|---|
| `src/VirGo.Application/Common/Paging.cs` | `PageRequest`, `PagedList<T>` |
| `src/VirGo.Api/Paging/PageQuery.cs` | Validación de `page`/`pageSize` y bloque `page` |
| `MarketplaceAbstractions.cs`, `EventContracts.cs` | Firmas con `PageRequest?` |
| `MarketplaceRepositories.cs`, `EventRepositories.cs` | `Skip`, `Limit(Fetch)` y orden estable, en memoria y MongoDB |
| `Caching/CachedVenueRepository.cs` | La página entra en la llave de lista |
| `VenuesController`, `QuotesController`, `BookingsController`, `EventsController` | Parámetros, validación y bloque `page` |
| `tests/VirGo.UnitTests/PagingTests.cs`, `tests/VirGo.IntegrationTests/PaginationTests.cs` | CA-01 a CA-06 |
