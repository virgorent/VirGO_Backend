# Spec — 111 Salones cercanos a la ubicación del usuario

| Campo | Valor |
|---|---|
| Módulo | `111-salones-cercanos` |
| Versión | 0.1.0 |
| Estado | Aprobado por Karasu (2026-12-02, «sí, apruebo los dos specs») |
| Fecha | 2026-12-02 |
| Constitución | v1.2.0 ratificada |
| Modifica | `007-venues-catalog` (`GET /api/v1/venues`) |
| Consumido por Móvil | Mapa del visitante y Explorar (MapLibre + OpenFreeMap, decisión de Karasu 2026-12-02) |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

La app mostrará un mapa real con la ubicación del usuario y los salones cercanos. Los salones ya guardan su punto (`venues.location`, GeoJSON) y la base ya tiene el índice `location_2dsphere_status_1`, pero la API no lee esas coordenadas ni permite buscar por cercanía.

Objetivo: que `GET /api/v1/venues` devuelva la ubicación de cada salón y, si se envía un punto, solo los salones dentro de un radio, ordenados del más cercano al más lejano, con su distancia.

## 2. Contrato

`GET /api/v1/venues?lat={lat}&lng={lng}&radiusKm={radio}` — anónimo, como el catálogo actual. Se combina con `zone`, `category`, `page` y `pageSize`.

| Parámetro | Regla |
|---|---|
| `lat` | −90 a 90. Obligatorio si viene `lng` |
| `lng` | −180 a 180. Obligatorio si viene `lat` |
| `radiusKm` | 0.5 a 50; por defecto 10. Solo con `lat` y `lng` |

Cada salón de la lista agrega:

```json
{ "location": { "type": "Point", "coordinates": [-100.3899, 20.5888] }, "distanceKm": 1.4 }
```

- `location` va en GeoJSON (`[lng, lat]`), igual que `VenueLocationDto` de la app; se omite si el salón no tiene punto.
- `distanceKm` (1 decimal) solo aparece en búsquedas con `lat`/`lng`.
- Sin `lat`/`lng`, la respuesta es la de hoy más `location`.

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Con `lat` y `lng`, solo se devuelven salones **publicados** a `radiusKm` o menos, ordenados por distancia ascendente. |
| RF-02 | Los salones sin punto no aparecen en búsquedas por cercanía. |
| RF-03 | `zone`, `category` y la paginación (`103`) funcionan igual con o sin ubicación. |
| RF-04 | Valores fuera de rango, no numéricos o `lat` sin `lng` responden `400` con el campo en `errors`. |
| RF-05 | La lista y el detalle (`GET /venues/{id}`) devuelven `location` cuando existe. |

## 4. Requerimientos no funcionales

| ID | Requerimiento |
|---|---|
| RNF-01 | **Privacidad:** la ubicación del usuario no se guarda, no se registra en logs y las búsquedas por cercanía no usan la caché de Redis. |
| RNF-02 | **Rendimiento:** MongoDB `$geoNear` sobre el índice `2dsphere` existente; sin cambios de esquema (lo administra `VirGo-Database`). |
| RNF-03 | **Costo:** $0. |

## 5. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** salones a 1, 9 y 14 km, **cuando** se busca con `radiusKm=10`, **entonces** llegan los de 1 y 9 km, en ese orden, con su `distanceKm`. |
| CA-02 | **Dado** ningún salón en el radio, **cuando** se busca, **entonces** responde `200` con `data: []`. |
| CA-03 | **Dado** `lat=91`, `lng` sin `lat`, `radiusKm=0` o `radiusKm=51`, **cuando** se pide, **entonces** responde `400` con el campo en `errors`. |
| CA-04 | **Dado** un salón con punto, **cuando** se pide la lista o el detalle sin ubicación, **entonces** trae `location` en GeoJSON y no trae `distanceKm`. |
| CA-05 | **Dado** un borrador cercano, **cuando** se busca por cercanía, **entonces** no aparece. |
| CA-06 | **Dado** el despliegue, **cuando** se busca con un punto de Querétaro, **entonces** responde `200` (aunque no haya salones). |
