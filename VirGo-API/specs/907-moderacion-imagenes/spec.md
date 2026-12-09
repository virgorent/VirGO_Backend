# Spec — 907 Moderación de fotos con Amazon Rekognition

| Campo | Valor |
|---|---|
| Módulo | `907-moderacion-imagenes` |
| Versión | 0.1.0 |
| Estado | Aprobado por Karasu (2026-12-08) |
| Fecha | 2026-12-08 |
| Constitución | v1.3.0 (propuesta) |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Los dueños y proveedores suben fotos que ve cualquier persona en el catálogo (spec `904`). Hoy la API solo revisa que el archivo sea un JPG o PNG real. Este spec agrega una **revisión automática del contenido** antes de publicar la foto, para que no se publiquen desnudos, violencia explícita, símbolos de odio ni gestos ofensivos. Cubre lo que `904` dejaba fuera de alcance («Moderación automática del contenido de la imagen»).

## 2. Historias

| ID | Historia |
|---|---|
| HT-01 | Como **cliente**, quiero que el catálogo no muestre contenido sexual, violento u ofensivo. |
| HT-02 | Como **dueño o proveedor**, quiero saber si una foto no se aceptó para elegir otra. |
| HT-03 | Como **responsable de la plataforma**, quiero que una foto no se publique si no se pudo revisar. |

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | `POST /api/v1/uploads/confirm`, después de validar la llave, el tamaño y los bytes (`904` RF-07) y **antes** de mover la foto de `pending/` a `uploads/`, la revisa con Amazon Rekognition `DetectModerationLabels`. Rekognition lee la foto directo de S3; la API no la descarga. |
| RF-02 | Se bloquea la foto si aparece, con confianza de **70 % o más**, alguna de estas etiquetas (taxonomía v7 de Rekognition), ya sea como etiqueta o como etiqueta padre: |
| | • Nivel 1 completo: `Explicit`, `Violence`, `Visually Disturbing`, `Hate Symbols`, `Rude Gestures` (y `Explicit Nudity`, nombre de la taxonomía v6). |
| | • De `Non-Explicit Nudity of Intimate parts and Kissing`, solo: `Obstructed Intimate Parts` (con `Obstructed Female Nipple` y `Obstructed Male Genitalia`), `Partially Exposed Female Breast`, `Partially Exposed Buttocks` e `Implied Nudity`. |
| RF-03 | **No** se bloquean: `Swimwear or Underwear` (albercas), `Kissing on the Lips` (bodas), `Bare Back` y `Exposed Male Nipple` (eventos al aire libre), `Alcohol` (bebidas de un evento), `Gambling` y `Drugs & Tobacco`. La taxonomía v7 no separa drogas ilegales de tabaco o medicamentos, así que bloquearla rechazaría fotos normales; se revisa por reporte. |
| RF-04 | Foto bloqueada: la API **borra** el archivo de `pending/` y responde **400** `application/problem+json` con `errors.file = ["La foto no está permitida: contiene contenido inapropiado."]`. La respuesta no dice qué etiqueta se detectó. |
| RF-05 | Rekognition no responde (error, límite o más de **5 s**): la foto **no se publica** (falla cerrada), el archivo se queda en `pending/` (se borra solo a 1 día) y la API responde **503** «No pudimos revisar la foto. Intenta de nuevo.». |
| RF-06 | Sin bucket configurado (local y pruebas) se usa un moderador en memoria que permite todo salvo lo que la prueba marque. |

## 4. Requerimientos no funcionales

| ID | Requerimiento |
|---|---|
| RNF-01 | **Seguridad:** permiso IAM mínimo `rekognition:DetectModerationLabels` (la acción no admite permisos por recurso, por eso `Resource: "*"`). Rekognition lee S3 con el `s3:GetObject` que la Lambda ya tiene sobre `pending/*`. |
| RNF-02 | **Privacidad:** la bitácora solo registra la decisión y la categoría; nunca la llave de la foto ni el usuario. Las fotos ya son públicas en el catálogo; aun así, AWS puede usar el contenido analizado por Rekognition para mejorar el servicio salvo que se active la *política de exclusión de servicios de IA* de AWS Organizations (sin costo; se activa por decisión de Karasu, P-02). |
| RNF-03 | **Costo:** `DetectModerationLabels` es una API del grupo 2 de Rekognition Image. La capa gratuita de AWS incluye **1,000 imágenes al mes durante 12 meses**; después cuesta **~US$0.001 por imagen** (US$1 por cada 1,000). Las cuentas nuevas de AWS (plan Free) consumen sus **créditos** antes de cobrar: Karasu revisa en **Billing → Credits** cuánto queda. Se recomienda una alerta de **AWS Budgets** (por ejemplo, US$1 al mes) para enterarse antes de cualquier cargo. Con el volumen esperado (decenas de fotos al mes) el costo es $0. |
| RNF-04 | **Rendimiento:** la revisión agrega ~0.3–1 s a la confirmación; el límite es 5 s. |
| RNF-05 | **Trazabilidad:** el permiso está en `infra/template.yaml`; la regla de bloqueo en `ModerationPolicy` con pruebas unitarias por categoría. |

## 5. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una foto normal de un salón, **cuando** se confirma, **entonces** responde 200 y la foto queda en `uploads/`. |
| CA-02 | **Dado** una foto con una categoría bloqueada, **cuando** se confirma, **entonces** responde 400 con `errors.file`, no nombra la categoría y la foto se borra de `pending/`. |
| CA-03 | **Dado** que Rekognition falla, **cuando** se confirma, **entonces** responde 503 y la foto no se publica. |
| CA-04 | **Dado** etiquetas permitidas (traje de baño, beso, alcohol) o confianza menor a 70 %, **cuando** se evalúan, **entonces** la foto se permite. |
| CA-05 | **Dado** el stack desplegado, **cuando** se confirma una foto real desde el teléfono, **entonces** responde 200 (Rekognition tiene permiso y lee S3). |

## 6. Seguridad y privacidad

| Amenaza | Control |
|---|---|
| Publicar contenido sexual, violento u ofensivo | Revisión con Rekognition antes de publicar (RF-01, RF-02). |
| Saltarse la revisión si el servicio falla | Falla cerrada (RF-05). |
| Aprender a evadir el filtro con la respuesta | La respuesta no nombra la etiqueta (RF-04). |
| Fuga de datos en bitácora | Solo decisión y categoría (RNF-02). |

## 7. Fuera de alcance

- Moderar fotos que ya están publicadas (se revisan por reporte).
- Moderación de texto (ya existe el filtro de texto) y de imágenes de chat (el chat no admite imágenes).
- Revisión humana o apelación.
- Ajustar el umbral por categoría.

## 8. Supuestos, dependencias y preguntas abiertas

**Dependencias**

- `904-medios-s3-cloudfront` (bucket, `pending/` y `/uploads/confirm`).

**Preguntas abiertas**

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | La app muestra hoy el texto genérico de imagen inválida ante un 400 de `/uploads/confirm`. ¿Se muestra el mensaje del servidor? | **Resuelta (Karasu, 2026-12-08): sí**; la app muestra `errors.file` del 400 y el `title` del 503. Se pidió a Cesar. |
| P-02 | ¿Se activa la política de exclusión de servicios de IA de AWS? | **Resuelta (Karasu, 2026-12-08): sí**; se activa en AWS Organizations y se menciona en el aviso de privacidad. |
