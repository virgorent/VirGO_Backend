# Plan — 111 Salones cercanos a la ubicación del usuario

| Campo | Valor |
|---|---|
| Módulo | `111-salones-cercanos` |
| Estado | Aprobado por Karasu (2026-12-02) |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Decisiones

| ID | Decisión | Alternativas | Motivo |
|---|---|---|---|
| ADR-111-1 | `$geoNear` en una agregación de MongoDB | `$geoWithin` + ordenar en memoria | `$geoNear` filtra y ordena por distancia en el servidor con el índice `2dsphere` existente |
| ADR-111-2 | `Venue.Coordinates` como `[lng, lat]` (orden GeoJSON) | Propiedades `Latitude`/`Longitude` | Es el formato guardado en `venues.location` y el que espera la app |
| ADR-111-3 | Sin caché para búsquedas por cercanía | Llave con la ubicación redondeada | Cada usuario consulta desde un punto distinto (poco acierto) y guardar ubicaciones en Redis expone datos de ubicación |
| ADR-111-4 | Radio máximo 50 km, 10 por defecto | Sin límite | El catálogo es de Querétaro; acota la consulta |
| ADR-111-5 | Distancia en memoria con la fórmula de Haversine | — | El repositorio en memoria (pruebas y local) debe comportarse igual que MongoDB |

## 2. Archivos

| Archivo | Cambio |
|---|---|
| `Domain/Marketplace/Venue.cs` | `Coordinates` opcional y `NearbyVenue` |
| `Application/Marketplace/MarketplaceAbstractions.cs` | `GeoQuery` y `ListNearbyAsync` |
| `Infrastructure/MarketplaceRepositories.cs` | Leer `location`; `ListNearbyAsync` en memoria (Haversine) y MongoDB (`$geoNear`) |
| `Infrastructure/Caching/CachedVenueRepository.cs` | `ListNearbyAsync` sin caché |
| `Api/Controllers/VenuesController.cs` | `lat`, `lng`, `radiusKm`, `location` y `distanceKm` |
| Pruebas | `GeoDistanceTests` (unitarias) y `NearbyVenuesTests` (integración) |
