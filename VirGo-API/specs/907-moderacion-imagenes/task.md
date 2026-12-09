# Tareas — 907 Moderación de fotos con Amazon Rekognition

| Campo | Valor |
|---|---|
| Módulo | `907-moderacion-imagenes` |
| Versión | 0.1.0 |
| Estado | Aprobado por Karasu (2026-12-08) |
| Fecha | 2026-12-08 |
| Spec / Plan / Check | [spec.md](spec.md) · [plan.md](plan.md) · [check.md](check.md) |
| Constitución | v1.3.0 (propuesta) |

**Estados:** ⏳ Pendiente · 🔄 En curso · ✅ Hecha (con evidencia) · ⛔ Bloqueada

| ID | Tarea | Depende de | Responsable | Verificación | Estado |
|---|---|---|---|---|---|
| T90701 | `IImageModerator`, `ModerationResult` y `ModerationPolicy` (lista de categorías, umbral 70) | — | `dev-dotnet` | `ImageModerationTests` | ✅ |
| T90702 | `UploadHandler.ConfirmAsync`: moderar antes de publicar; 400 y borrado si se bloquea, 503 si no responde | T90701 | `dev-dotnet` | CA-01 a CA-03 (`UploadTests`, `ImageModerationTests`) | ✅ |
| T90703 | `RekognitionImageModerator` (S3Object, 5 s, falla cerrada), `InMemoryImageModerator` y registro en `AddMedia` | T90701 | `dev-dotnet` | `ImageModerationTests` | ✅ |
| T90704 | `template.yaml`: `rekognition:DetectModerationLabels` en la API | — | `devops-aws` | cfn-lint, Checkov | ✅ local |
| T90705 | 🧑 Desplegar (develop → release → main y API Deploy) | T90702–T90704 | `devops-aws` | Workflow en verde | ⏳ |
| T90706 | 🧑 Subir una foto real desde el teléfono y registrar el costo | T90705 | `qa` | CA-05; `memoria.md` | ⏳ |

## Matriz de trazabilidad

| Requerimiento / Criterio | Tareas |
|---|---|
| RF-01, RF-04, RF-05 | T90702 |
| RF-02, RF-03 | T90701 |
| RF-06 | T90703 |
| RNF-01 | T90704 |
| RNF-02, RNF-04 | T90703 |
| RNF-03 | T90706 |
| CA-01 … CA-05 | T90702 · T90702 · T90702 · T90701 · T90706 |
