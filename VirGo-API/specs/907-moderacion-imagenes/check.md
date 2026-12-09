# Check — 907 Moderación de fotos con Amazon Rekognition

Cada casilla lleva evidencia. El módulo se marca *Cerrado* solo con todo en ✅ o ➖ justificado.

**Leyenda:** ✅ Cumple · ➖ No aplica (justificar) · ⏳ Pendiente

| Campo | Valor |
|---|---|
| Módulo | `907-moderacion-imagenes` |
| Estado del spec | Aprobado por Karasu (2026-12-08) |
| Revisó | — |
| Fecha de cierre | — |

## 1. Especificación y gobernanza

| Control | Evidencia | Estado |
|---|---|---|
| Spec aprobado | Karasu, 2026-12-08 («sí, apruebo, hazlo con Rekognition») | ✅ |
| Revisión del equipo | PR a `develop` | ⏳ |
| Constitution Check sin ❌ | [plan.md](plan.md#3-constitution-check) | ✅ |

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 Foto normal se publica | `UploadTests.FullFlowConfirmsARealJpeg` | ✅ |
| CA-02 Foto bloqueada: 400, sin nombrar la etiqueta y borrada | `UploadTests.ConfirmRejectsAndDeletesAPhotoBlockedByModeration`, `ImageModerationTests.ConfirmDeletesBlockedPhotosWithoutNamingTheCategory` | ✅ |
| CA-03 Rekognition falla: 503 y no se publica | `UploadTests.ConfirmIs503AndDoesNotPublishWhenModerationIsUnavailable`, `ImageModerationTests.ServiceErrorsFailClosed`, `NetworkErrorsFailClosed` | ✅ |
| CA-04 Etiquetas permitidas y umbral | `ImageModerationTests.AllowsNormalEventPhotos`, `IgnoresLabelsBelowTheConfidenceThreshold` | ✅ |
| CA-05 Foto real en producción | Humo tras el despliegue | ⏳ |

## 3. DevSecOps

| Control | Evidencia | Estado |
|---|---|---|
| Build sin advertencias | `dotnet build VirGo.slnx -c Release -warnaserror` | ✅ |
| Pruebas | Unit 201, Integration 335 (+3 omitidas sin Redis), Security 38, Contract 32, Database 106 (+4 omitidas) | ✅ |
| IaC (cfn-lint, Checkov) | `api-iac` en el PR | ⏳ |
| Dependencias | `dependency-review` en el PR | ⏳ |
| Costo registrado | `memoria.md` tras un mes en producción | ⏳ |
