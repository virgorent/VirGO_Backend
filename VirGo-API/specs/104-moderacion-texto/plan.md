# Plan — 104 Moderación de texto

| Campo | Valor |
|---|---|
| Módulo | `104-moderacion-texto` |
| Estado | Propuesto — pendiente de aprobación de Karasu |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Resumen técnico

`TextModeration` (en `VirGo.Application.Moderation`) carga una vez la lista embebida y expone `IsOffensive(text)` y `Check(errors, field, value)`. Cada validador de los controladores llama a `Check` junto a sus reglas de longitud.

## 2. Decisiones técnicas (ADR)

| ADR | Decisión | Alternativas descartadas | Motivo |
|---|---|---|---|
| ADR-104-1 | Lista de bloqueo propia por palabra completa, con raíces | Buscar subcadenas; servicio externo (Perspective, Bedrock) | Las subcadenas bloquean palabras inocentes (problema de Scunthorpe); los servicios externos cuestan, mandan datos fuera y Bedrock está apagado ($0) |
| ADR-104-2 | Normalizar acentos, leet y repeticiones antes de comparar | Lista con todas las variantes | Una lista corta cubre más evasiones y es más fácil de revisar |
| ADR-104-3 | La «ñ» se conserva al quitar acentos | Convertirla en «n» | «coño» → «cono» bloquearía una palabra inocente |
| ADR-104-4 | Las letras repetidas se prueban de tres formas (original, reducidas a una y reducidas a dos) | Reducir siempre a una | Reducir siempre a una convierte «perra» en «pera» y obligaría a bloquear palabras inocentes |
| ADR-104-5 | Error genérico «Contiene palabras no permitidas.» sin repetir la palabra | Decir qué palabra falló | No refleja el texto ofensivo en la respuesta ni en logs |
| ADR-104-6 | Se excluyen de la lista palabras con uso inocente frecuente en eventos (pinche de cocina, polla, pito, concha, perra, zorra, pene) | Incluirlas | Prefiere no bloquear a un usuario legítimo; la lista se amplía por PR si hay abuso |

## 3. Archivos

| Archivo | Cambio |
|---|---|
| `src/VirGo.Application/Moderation/TextModeration.cs` | Normalización, búsqueda y `Check` |
| `src/VirGo.Application/Moderation/blocklist.txt` | Lista (recurso embebido) |
| `src/VirGo.Application/VirGo.Application.csproj` | `EmbeddedResource` |
| `AuthController`, `VenuesController`, `EventsController`, `QuotesController` | `TextModeration.Check` en los campos del alcance |
| `tests/VirGo.UnitTests/TextModerationTests.cs` | CA-02, CA-03, CA-05 y rendimiento |
| `tests/VirGo.IntegrationTests/ModerationTests.cs` | CA-01 y CA-04 |
