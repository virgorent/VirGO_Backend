# Spec — 008 Crear cotizacion

| Campo | Valor |
|---|---|
| Endpoint | `POST /api/v1/quotes` |
| Fuente de datos | `API-HANDOFF.md` §4.4 `quotes` y §9.8 |
| Estado | Implementación local; despliegue pendiente |

## Criterios de aceptación

- Solo un cliente autenticado puede crear una cotización.
- El destino `venue` debe existir y estar publicado.
- El servidor genera `clientName`, `target.name`, fechas, UUID y estado `sent`.
- La entrada inválida devuelve `400`; venue inexistente devuelve `404`.

## Contrato móvil verificado — PR #54

La app llama `POST /api/v1/quotes` con `target: { type, id }`, `eventType`, `eventDate`, `guests` y `message` opcional. No envía `eventId`, `clientName` ni `target.name`; esos campos no se deben requerir del cliente. La app consume la respuesta como `QuoteDto` (`id`, cliente/destino/evento, `status`, `response`, `createdAt`).

El request vigente de este spec no debe agregar `eventId` como obligatorio. El destino debe corresponder a un recurso publicado y su nombre se resuelve en servidor. La app #54 documenta cotizaciones a salones; admitir proveedores requiere contrato coordinado y no se infiere de esta interfaz.
