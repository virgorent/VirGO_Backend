# Spec — 906 Inteligencia artificial con Gemini

| Campo | Valor |
|---|---|
| Módulo | `906-ia-bedrock` (el nombre de la carpeta se conserva; el proveedor ahora es Gemini) |
| Versión | 0.2.0 |
| Estado | Aprobado por Karasu (2026-12-02) |
| Fecha | 2026-12-02 |
| Constitución | v1.3.0 (propuesta) |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

La app ya consume dos pantallas de IA (`012-ia-studio` y `013-asistente-ia` en Móvil). Este spec las conecta a **Google Gemini en su plan gratuito**, que no cobra: al llegar a su cuota responde 429 y no genera cargos mientras el proyecto de Google no tenga facturación.

Amazon Bedrock queda **apagado**. Solo se considera como respaldo, en otro spec, si se aprueba un tope de gasto que lo corte antes de cobrar.

## 2. Historias

| ID | Historia |
|---|---|
| HT-01 | Como **cliente**, quiero preguntarle al asistente sobre mi evento y recibir una respuesta en segundos. |
| HT-02 | Como **cliente**, quiero ideas de decoración con un costo estimado según mi tipo de evento, invitados y presupuesto. |
| HT-03 | Como **responsable del proyecto**, quiero que la IA nunca genere costos. |

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | `POST /api/v1/assistant/messages` (rol `client`, 201) recibe `message` (1–500), `eventId` opcional y `history` (máximo 10 turnos `user`/`assistant`). Devuelve `{id, reply, uncertain, createdAt}`. |
| RF-02 | `POST /api/v1/ai/ideas` (rol `client`, 200) recibe `eventType` opcional, `guests` (1–5000) y `budget` opcional. Devuelve `{data:[{title, description, cost}]}` con 6 ideas como máximo y el costo en MXN. |
| RF-03 | Cada persona tiene un máximo de peticiones de IA al día (`Assistant__DailyLimitPerUser`, inicial 20); al superarlo recibe 429 en Problem Details. |
| RF-04 | Hay un tope global al día (`Assistant__GlobalDailyLimit`, inicial 500); al superarlo, o si Gemini agota su cuota, la API responde 503. |
| RF-05 | Con `Assistant__Enabled = false` (valor por defecto) o sin `Gemini:ApiKey`, los dos endpoints responden 503 y no llaman al proveedor. |
| RF-06 | Las instrucciones del sistema limitan la IA a la planeación de eventos y le prohíben pedir o repetir datos personales. |
| RF-07 | Con `eventId`, el asistente usa como contexto el tipo, invitados, presupuesto, horas y fecha del evento. Un evento ajeno o inexistente responde 404. |

## 4. Requerimientos no funcionales

| ID | Requerimiento |
|---|---|
| RNF-01 | **Costo:** $0. La clave es del plan gratuito y el proyecto de Google no tiene facturación. Nunca se activa «Configurar la facturación». |
| RNF-02 | **Secretos:** la clave vive en SSM como `SecureString` (`/virgo/prod/Gemini/ApiKey`), viaja en el encabezado `x-goog-api-key` y no aparece en URL, logs ni errores. |
| RNF-03 | **Privacidad:** antes de enviar texto se reemplazan correos, teléfonos y números de tarjeta. El contexto del evento no incluye su nombre ni el del salón. La API no guarda las conversaciones: el historial lo conserva la app. |
| RNF-04 | **Rendimiento:** tiempo máximo de 15 s por llamada; respuesta corta (600 *tokens* como máximo). |

## 5. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** `Assistant__Enabled = false`, **cuando** pido ideas, **entonces** recibo 503 y no se llama al proveedor. |
| CA-02 | **Dado** una persona que ya hizo 20 peticiones hoy, **cuando** hace otra, **entonces** recibe 429. |
| CA-03 | **Dado** el asistente activo, **cuando** pregunto cuántos meseros necesito, **entonces** recibo una respuesta en español en menos de 15 s. |
| CA-04 | **Dado** un texto con correo, teléfono o tarjeta, **cuando** se envía al modelo, **entonces** esos datos van reemplazados. |
| CA-05 | **Dado** datos inválidos (mensaje de 501 caracteres, `eventId` no UUID, invitados en 0), **entonces** recibo 400 con el error por campo. |

## 6. Seguridad y privacidad

| Amenaza | Control |
|---|---|
| Costos | Plan gratuito sin facturación, límite por persona, tope global y bandera de apagado. |
| *Prompt injection* | Instrucciones fijas; el modelo no tiene herramientas ni acceso a datos; solo se aceptan los roles `user` y `assistant` en el historial; la respuesta se obliga a un esquema JSON. |
| Fuga de datos personales | Filtro antes de enviar, sin nombres en el contexto y sin guardar conversaciones. |
| Fuga de la clave | SSM `SecureString`, encabezado y logs sin contenido. |

## 7. Fuera de alcance

- Generación de imágenes.
- Uso de herramientas o búsqueda en el catálogo por el modelo.
- Respaldo con Bedrock (requiere su propio spec con tope de gasto).

## 8. Supuestos, dependencias y decisiones

**Dependencias:** `043`–`051` (eventos), Redis para los contadores.

**Decisiones**

| # | Decisión | Fecha |
|---|---|---|
| D-01 | Gemini en plan gratuito en lugar de Bedrock; Bedrock apagado. | 2026-12-02 |
| D-02 | Modelo `gemini-3.5-flash-lite`: `gemini-2.5-flash-lite` ya no está disponible para cuentas nuevas. | 2026-12-02 |
| D-03 | Si Redis falla, el contador deja pasar la petición: el proveedor no cobra y tiene su propia cuota. | 2026-12-02 |
