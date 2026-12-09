# Plan — 907 Moderación de fotos con Amazon Rekognition

| Campo | Valor |
|---|---|
| Módulo | `907-moderacion-imagenes` |
| Versión | 0.1.0 |
| Estado | Aprobado por Karasu (2026-12-08) |
| Fecha | 2026-12-08 |
| Spec | [spec.md](spec.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |
| Constitución | v1.3.0 (propuesta) |

## 1. Resumen técnico

- **Application:** `IImageModerator.CheckAsync(key)` → `ModerationResult` (`Allowed`, `Blocked(categoría)`, `Unavailable`) y `ModerationPolicy` (regla pura de bloqueo con umbral 70). `UploadHandler.ConfirmAsync` llama al moderador entre la revisión de bytes y `PromoteAsync`; nuevo `UploadOutcomeKind.ModerationUnavailable` → 503.
- **Infrastructure:** `RekognitionImageModerator` (`AWSSDK.Rekognition` 4.1.0.4) con `Image.S3Object {Bucket, Name}`, `MinConfidence = 70` y límite de 5 s; atrapa `AmazonServiceException`, `HttpRequestException` y el tiempo agotado → `Unavailable`. `InMemoryImageModerator` para local y pruebas.
- **DI:** con `Media:Bucket` se registra Rekognition; sin bucket, el moderador en memoria.
- **IaC:** `rekognition:DetectModerationLabels` en la política de `VirGoApiFunction`.

## 2. Contexto técnico

| Aspecto | Decisión |
|---|---|
| Servicio | Amazon Rekognition Image, `DetectModerationLabels` (taxonomía v7) |
| Región | La de la Lambda (`us-east-1`), la misma del bucket |
| Lectura de la foto | `S3Object`: Rekognition usa los permisos de la Lambda (`s3:GetObject` en `pending/*`) |

## 3. Constitution Check

| Art. | Tema | Resultado | Cómo se cumple |
|---|---|---|---|
| V | Seguridad | ✅ | Permiso mínimo, falla cerrada, respuesta sin etiquetas |
| VII | Costo cero | ✅ con aviso | 1,000 imágenes al mes gratis 12 meses; después ~US$0.001 por imagen. Aprobado por Karasu; alerta de Budgets recomendada |
| VII.4 | IaC | ✅ | Permiso en `template.yaml` |

## 4. Estructura

```text
src/VirGo.Application/Media/ImageModeration.cs         # IImageModerator, ModerationResult, ModerationPolicy
src/VirGo.Application/Media/Uploads.cs                 # ConfirmAsync con moderación
src/VirGo.Infrastructure/Media/ImageModerators.cs      # Rekognition y en memoria
src/VirGo.Infrastructure/DependencyInjection.cs        # AddMedia
src/VirGo.Api/Controllers/UploadsController.cs         # 503 de moderación
infra/template.yaml                                    # rekognition:DetectModerationLabels
```

## 5. Decisiones técnicas (ADR)

| ADR | Decisión | Alternativas descartadas | Motivo |
|---|---|---|---|
| ADR-54 | Rekognition `DetectModerationLabels` sobre el objeto en S3 | Modelo en el teléfono; Gemini con imagen; revisión manual | Servicio administrado de AWS, sin descargar la foto en la Lambda, costo ~$0 con el volumen esperado |
| ADR-55 | Falla cerrada (503) si Rekognition no responde | Publicar sin revisar | Una foto sin revisar podría quedar pública |
| ADR-56 | Bloqueo por lista de categorías, no por cualquier etiqueta | Bloquear todo lo que Rekognition marque | Las fotos de eventos (albercas, bodas, bebidas) darían falsos positivos |

## 6. Diseño

### 6.1 Flujo de `POST /uploads/confirm`

1. Llave válida y propia → 2. existe en `pending/` → 3. tamaño y bytes reales → 4. **moderación** → 5. `pending/` → `uploads/` y 200 `{url}`.

En el paso 4: `Blocked` borra el archivo y responde 400 `errors.file`; `Unavailable` responde 503 y deja el archivo en `pending/`.

### 6.2 Checkov

`Resource: "*"` en `rekognition:DetectModerationLabels` es obligatorio porque la acción no admite permisos por recurso; no es una acción de escritura ni de permisos.

## 7. DevSecOps y CI/CD

| Gate | Herramienta | Cuándo |
|---|---|---|
| Build | `dotnet build -warnaserror` | PR |
| Pruebas | Unit, Integration, Security, Contract, Database | PR |
| IaC | cfn-lint, Checkov | PR |
| Dependencias | `dependency-review` (AWSSDK.Rekognition, Apache-2.0) | PR |

## 8. Estrategia de pruebas

| Nivel | Dónde | Qué cubre |
|---|---|---|
| Unidad | `ImageModerationTests` | Categorías bloqueadas y permitidas, umbral, solicitud a S3, mapeo de etiquetas, falla cerrada, borrado al bloquear |
| Integración | `UploadTests` | 400 por foto bloqueada (sin nombrar la etiqueta) y 503 sin publicar |
| Humo | T90706 | Foto real desde el teléfono tras el despliegue |

## 9. Riesgos y mitigaciones

| Riesgo | Mitigación |
|---|---|
| Falsos positivos (foto válida rechazada) | Umbral 70 y lista corta; se ajusta con evidencia |
| Cobro al terminar la capa gratuita o los créditos | Alerta de AWS Budgets; volumen bajo |
| Rekognition lento | Límite de 5 s y 503 para reintentar |

## 10. Fases

| Fase | Contenido | Tareas |
|---|---|---|
| F0 | Código, pruebas e IaC | T90701–T90704 |
| F1 | Despliegue y humo | T90705–T90706 |
