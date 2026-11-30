# Spec — 104 Push notifications with FCM

| Campo | Valor |
|---|---|
| Módulo | `104-push-fcm` |
| Versión | 0.1.0 |
| Estado | Borrador |
| Fecha | 2026-11-30 |
| Dependencias | `099-colas-sqs`, `902-observabilidad`, `905-tareas-programadas` |
| Contrato móvil | Login/logout y permiso de notificaciones |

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
| RF-02 | `DELETE /api/v1/devices/{token}` elimina únicamente un token perteneciente al usuario autenticado. El token se recibe URL-encoded. |
| RF-03 | Registrar el mismo token dos veces es idempotente y no crea duplicados. |
| RF-04 | Un token inválido o rechazado por FCM se marca inactivo o se elimina; no se reintenta indefinidamente. |
| RF-05 | Cuando una cotización pasa a `answered`, se envía push al cliente y se conserva el `notice` interno. |
| RF-06 | Cuando se crea una cotización dirigida a un salón, se envía push al propietario del salón y se conserva el `notice` interno. |
| RF-07 | Cuando se crea una reserva, se envía push al cliente y al propietario del salón; cada destinatario recibe como máximo una notificación por evento. |
| RF-08 | La entrega push es asíncrona mediante `099-colas-sqs`; la petición HTTP no espera a FCM. |
| RF-09 | El worker usa FCM HTTP v1 con una cuenta de servicio de Firebase cargada desde SSM Parameter Store SecureString. |
| RF-10 | Si FCM falla, el worker registra el error, aplica reintento limitado y envía el mensaje a DLQ según la política de `099`. |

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

Responde `200` con el dispositivo registrado. Campos permitidos: `token`, `platform` (`android` por ahora) y `appVersion` opcional. No se acepta un `userId` desde el cliente.

### `DELETE /api/v1/devices/{token}`

Auth: cualquier usuario autenticado. Responde `204` si el token era del usuario o no existía. No revela si otro usuario tiene ese token.

## 5. Eventos push

Los jobs llevan solo identificadores y datos mínimos; nunca contraseñas, tokens de sesión ni datos de pago.

| Evento | Destinatario | Título | Ruta |
|---|---|---|---|
| `quote.answered` | `quote.clientId` | `Cotización respondida` | `/quotes/{quoteId}` |
| `quote.created` | propietario del venue | `Nueva solicitud de cotización` | `/quotes/{quoteId}` |
| `booking.created` | cliente y propietario | `Reserva creada` | `/bookings/{bookingId}` |

El `notice` interno sigue siendo la fuente histórica. El push es una entrega adicional y no debe impedir guardar el aviso ni completar la operación principal.

## 6. Seguridad y privacidad

- El token FCM se considera dato identificador del dispositivo y solo se devuelve al dueño autenticado.
- La cuenta de servicio se guarda en SSM bajo `/virgo/{env}/Firebase/service-account-json` o parámetros equivalentes aprobados por infraestructura.
- IAM solo permite `ssm:GetParameter` sobre esos parámetros y `kms:Decrypt` sobre la clave correspondiente.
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
| CA-02 | Otro usuario no puede borrar ni consultar el token ajeno. |
| CA-03 | Una cotización respondida genera un `notice` y un job push para el cliente. |
| CA-04 | Una solicitud de cotización genera un `notice` y un job push para el propietario correcto. |
| CA-05 | Una reserva genera un job push para cliente y propietario sin duplicados. |
| CA-06 | FCM no disponible no rompe la operación principal y deja evidencia en logs/DLQ. |
| CA-07 | CI, análisis de secretos y esquema pasan sin credenciales Firebase en el repositorio. |
