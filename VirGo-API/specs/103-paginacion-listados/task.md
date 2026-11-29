# Tareas — 103 Paginación de listados

| Campo | Valor |
|---|---|
| Módulo | `103-paginacion-listados` |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T10301 | `PageRequest`, `PagedList<T>` y `PageQuery` | — | `dev-dotnet` | `PagingTests` | ✅ |
| T10302 | Repositorios con `Skip`, `Limit(Fetch)` y orden estable | T10301 | `dev-dotnet` | Compila | ✅ |
| T10303 | Página en la llave de caché del catálogo | T10302 | `dev-dotnet` | CA-06 | ✅ |
| T10304 | Controladores: parámetros, 400 por campo y bloque `page` | T10302 | `dev-dotnet` | `PaginationTests` | ✅ |
| T10305 | Pruebas CA-01 a CA-06 y suites completas | T10304 | `qa` | Salida de `dotnet test` | ✅ |
| T10306 | Registrar en `memoria.md` y avisar a Móvil | T10305 | `arquitecto` | Entrada del día | 🔄 (falta avisar a Móvil) |
