# Spec — 105 Notificaciones push con FCM

| Campo | Valor |
|---|---|
| Módulo | `105-push-fcm` |
| Versión | 0.2.0 |
| Estado | Aprobado por Karasu (2026-12-07) |
| Fecha | 2026-11-30 |
| Constitución | v1.3.0 (propuesta) |
| Dependencias | `099-colas-sqs`, `902-observabilidad`, `905-tareas-programadas` |
| Contrato móvil | Login/logout y permiso de notificaciones |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

La bandeja `notices` ya informa eventos dentro de la aplicación, pero no despierta al móvil cuando la app está cerrada. Este módulo agrega notificaciones push mediante Firebase Cloud Messaging (FCM) HTTP v1, sin guardar credenciales en el repositorio y sin sustituir la bandeja interna.

## 2. Historias

| ID | Historia |
|---|---|
| HT-01 | Como cliente, quiero recibir un aviso cuando un propietario responda mi cotización. |
| HT-02 | Como propietario, quiero recibir un aviso cuando un cliente cree una solicitud de cotización para mi salón. |
| HT-03 | Como cliente y propietario, quiero recibir un aviso cuando una reserva sea creada. |
| HT-04 | Como usuario, quiero registrar y retirar mis dispositivos sin exponer tokens de otros usuarios. |

## 3. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | `POST /api/v1/devices` registra o actualiza el token FCM del usuario autenticado. |
| RF-02 | `DELETE /api/v1/devices/{deviceId}` elimina únicamente un dispositivo perteneciente al usuario autenticado. El token FCM nunca aparece en la URL. |
| RF-03 | Registrar el mismo token dos veces es idempotente y no crea duplicados. |
| RF-04 | Registrar un token que ya pertenece a otro usuario lo reasigna al usuario autenticado, para soportar el cambio de cuenta en el mismo celular. |
| RF-05 | Un token inválido o rechazado por FCM se marca inactivo o se elimina; no se reintenta indefinidamente. |
| RF-06 | Cuando una cotización pasa a `answered`, se crea el `notice` interno y se envía push al cliente. |
| RF-07 | Cuando se crea una cotización dirigida a un salón, se crea el `notice` interno y se envía push al propietario del salón. |
| RF-08 | Cuando se crea una reserva, se envía push al cliente y al propietario del salón; cada destinatario recibe como máximo una notificación por evento. |
| RF-09 | La entrega push es asíncrona mediante `099-colas-sqs`; la petición HTTP no espera a FCM. |
| RF-10 | El worker usa FCM HTTP v1 con una cuenta de servicio de Firebase cargada desde SSM Parameter Store SecureString. |
| RF-11 | Si FCM falla, el worker registra el error, aplica reintento limitado y envía el mensaje a DLQ según la política de `099`. |
| RF-13 | Cuando se envía un mensaje de chat, se crea el `notice` interno y se envía push al otro participante (`type: message`, `id` = conversación). Agregado al implementar: el chat (`084`–`089`) llegó después de este spec. |
| RF-14 | Cuando el propietario cambia una reserva con `PATCH /api/v1/bookings/{id}/status`: `confirmed` crea un `notice` (`kind: booking`) y envía push «Reserva confirmada» al cliente; `cancelled` crea un `notice` (`kind: cancellation`) y envía push «Reserva cancelada» al cliente. Datos `{type: booking, id}`; la respuesta no espera a FCM. Pedido por Móvil y aprobado por Karasu con el push. |
| RF-12 | `token` tiene máximo 512 caracteres, `appVersion` máximo 20 caracteres y cada usuario puede tener aproximadamente 10 dispositivos activos. `POST /devices` tiene rate limit. |

## 4. Contratos

### `POST /api/v1/devices`

Auth: cualquier usuario autenticado.

```json
{
  "token": "fcm-registration-token",
  "platform": "android",
  "appVersion": "0.3.0"
}
```

Responde `200` con el dispositivo registrado, incluyendo un `deviceId` opaco generado por la API. Campos permitidos: `token` (máximo 512), `platform` (`android` por ahora) y `appVersion` opcional (máximo 20). No se acepta un `userId` desde el cliente. Si el token pertenecía a otra cuenta, se reasigna a la cuenta autenticada y se invalida la asociación anterior.

### `DELETE /api/v1/devices/{deviceId}`

Auth: cualquier usuario autenticado. Responde `204` si el dispositivo era del usuario o no existía. No revela si otro usuario tiene ese `deviceId`. El token FCM no se incluye en la URL para evitar que API Gateway lo capture en logs.

## 5. Eventos push

Los jobs llevan solo identificadores y datos mínimos; nunca contraseñas, tokens de sesión ni datos de pago.

| Evento | Destinatario | Título | Datos |
|---|---|---|---|
| `quote.answered` | `quote.clientId` | `Cotización respondida` | `{ "type": "quote", "id": "{quoteId}" }` |
| `quote.created` | propietario del venue | `Nueva solicitud de cotización` | `{ "type": "quote", "id": "{quoteId}" }` |
| `booking.created` | cliente y propietario | `Reserva creada` | `{ "type": "booking", "id": "{bookingId}" }` |
| `booking.confirmed` | cliente | `Reserva confirmada` | `{ "type": "booking", "id": "{bookingId}" }` |
| `booking.cancelled` | cliente | `Reserva cancelada` | `{ "type": "booking", "id": "{bookingId}" }` |
| `message.created` (`push.send`) | el otro participante | `Nuevo mensaje` | `{ "type": "message", "id": "{conversationId}" }` |

El canal de Android es `virgo_avisos`. El cuerpo visible es genérico: nunca incluye nombres, montos ni el texto del mensaje.

El `notice` interno sigue siendo la fuente histórica. El push es una entrega adicional y no debe impedir guardar el aviso ni completar la operación principal. La notificación no muestra datos personales en la pantalla de bloqueo; el cuerpo visible es genérico y los datos `{type, id}` se procesan solo al abrir la aplicación.

## 6. Seguridad y privacidad

- El token FCM se considera dato identificador del dispositivo y solo se devuelve al dueño autenticado.
- La cuenta de servicio se guarda como `SecureString` en SSM bajo `/virgo/prod/Firebase/ServiceAccountJson` (y el mismo nombre con el ambiente correspondiente); no se guardan claves en el repositorio.
- La identidad de ejecución solo recibe el rol `Firebase Cloud Messaging API Admin`; no se conceden permisos generales de Firebase ni acceso de escritura al repositorio.
- No se guardan archivos JSON de Firebase, `google-services.json`, tokens ni claves privadas en GitHub, el APK ni los logs.
- El móvil pide permiso de notificaciones en Android 13+ y puede funcionar sin concederlo.

## 7. Fuera de alcance

- iOS/APNs.
- Preferencias de tipos de notificación.
- Campañas masivas, topics y mensajes promocionales.
- Firebase Analytics.
- Notificaciones de pagos simulados.
- Creación automática del proyecto Firebase.

## 8. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | Un usuario registra un token; repetir la petición no crea otro documento. |
| CA-02 | Otro usuario no puede borrar ni consultar el dispositivo ajeno; el token no aparece en URLs ni logs de API Gateway. |
| CA-03 | Reutilizar un token desde otra cuenta lo reasigna y deja un solo propietario. |
| CA-04 | Una cotización respondida genera un `notice` y un job push para el cliente. |
| CA-05 | Una solicitud de cotización genera un `notice` y un job push para el propietario correcto. |
| CA-06 | Una reserva genera un job push para cliente y propietario sin duplicados. |
| CA-07 | FCM no disponible no rompe la operación principal y deja evidencia en logs/DLQ. |
| CA-08 | Los límites de token, versión, dispositivos y rate limit se aplican. |
| CA-09 | CI, análisis de secretos y esquema pasan sin credenciales Firebase en el repositorio. |
