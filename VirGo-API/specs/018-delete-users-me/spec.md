# Spec — 018 DELETE /users/me

| Campo | Valor |
|---|---|
| Módulo | `018-delete-users-me` |
| Endpoint | `DELETE /api/v1/users/me` |
| Versión | 1.1.0 |
| Estado | Propuesto: borrado definitivo. Implementación pedida por Karasu (2026-12-02); falta aprobar las reglas de la sección 2 |
| Fecha | 2026-12-02 |
| Grupo | Perfil de usuario |
| Fuente | `VirGo-Database/docs/API-HANDOFF.md` §9.3 |
| Consumido por Móvil | `021-favoritos-perfil` |
| Plan | [plan.md](plan.md) · Tareas: [task.md](task.md) · Verificación: [check.md](check.md) |

## 1. Contexto y objetivo

Permitir que cada persona borre su cuenta **de forma definitiva**: sus datos personales desaparecen de la base y el mismo correo puede registrarse de nuevo. Lo que otra persona necesita conservar (cotizaciones y reservas) se queda sin ningún dato que identifique a quien se fue.

La versión 1.0.0 solo anonimizaba al usuario y dejaba sus eventos, salones y avisos en la base.

## 2. Requerimientos funcionales

| ID | Requerimiento |
|---|---|
| RF-01 | Borrar el usuario y lo que solo le pertenece: sesiones, códigos de recuperación, avisos, eventos con sus invitados y pendientes, salones con sus fechas y estadísticas, perfil de proveedor con sus trabajos, favoritos, reseñas escritas, tarjetas, chats con sus mensajes y mensajes de IA o de contacto. |
| RF-02 | En las cotizaciones y reservas del cliente, reemplazar `clientId` por un id nuevo y aleatorio, `clientName` por «Cuenta eliminada» y quitar el mensaje libre y la llave de idempotencia. |
| RF-03 | Las cotizaciones abiertas (`sent`, `answered`) del cliente o hacia los salones del dueño pasan a `expired`. |
| RF-04 | Si la persona tiene una reserva `pending_payment` o `confirmed` con fecha de hoy en adelante (hora de México), como cliente o en sus salones, se responde **409** en Problem Details y no se borra nada. |
| RF-05 | En MongoDB todo ocurre en una sola transacción: o se borra todo o nada. |
| RF-06 | Los salones borrados salen del catálogo de inmediato (se invalida su caché). |

## 3. Requerimientos no funcionales

Aplican los del Art. IV (contrato), V (seguridad), VI.6 (longitudes) y VII (costo cero) de la constitución.

## 4. Criterios de aceptación

| ID | Criterio |
|---|---|
| CA-01 | **Dado** una persona autenticada sin reservas activas, **cuando** llama a `DELETE /api/v1/users/me`, **entonces** recibe 204 y su usuario ya no existe. |
| CA-02 | **Dado** una solicitud sin token o con uno inválido, **cuando** llega, **entonces** recibe 401 en Problem Details. |
| CA-03 | **Dado** una cuenta eliminada, **cuando** intenta iniciar sesión con sus credenciales anteriores, **entonces** recibe 401. |
| CA-04 | **Dado** una cuenta con varias sesiones, **cuando** solicita su eliminación, **entonces** todas las sesiones quedan invalidadas. |
| CA-05 | **Dado** una cuenta eliminada, **cuando** alguien se registra con el mismo correo, **entonces** recibe 201. |
| CA-06 | **Dado** un cliente con cotizaciones y reservas pasadas, **cuando** borra su cuenta, **entonces** el dueño las sigue viendo con «Cuenta eliminada» y las abiertas quedan vencidas. |
| CA-07 | **Dado** una reserva activa futura como cliente o en un salón propio, **cuando** pide borrar su cuenta, **entonces** recibe 409 y la cuenta sigue igual. |
| CA-08 | **Dado** un dueño sin reservas activas, **cuando** borra su cuenta, **entonces** sus salones dejan de aparecer en el catálogo. |

## 5. Fuera de alcance

- Otros endpoints del grupo Perfil de usuario.
- Cambiar la estructura de MongoDB: la administra `VirGo-Database`.
- Copias de seguridad de Atlas: el plan M0 no las guarda.

## 6. Preguntas abiertas

| # | Pregunta | Responsable |
|---|---|---|
| P-01 | ¿Se aprueban las reglas RF-01 a RF-06, en especial el 409 con reservas activas y que los chats se borren para ambas partes? | Karasu |
| P-02 | Móvil debe mostrar el mensaje del 409 en lugar de cerrar la sesión. | Cesar |
