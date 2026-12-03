# Check — 906 Inteligencia artificial con Gemini

Cada casilla lleva evidencia. El módulo se marca *Cerrado* solo con todo en ✅ o ➖ justificado.

**Leyenda:** ✅ Cumple · ➖ No aplica (justificar) · ⏳ Pendiente

| Campo | Valor |
|---|---|
| Módulo | `906-ia-bedrock` |
| Estado del spec | Aprobado por Karasu (2026-12-02) |
| Revisó | — |
| Fecha de cierre | — |

## 1. Especificación y gobernanza

| Control | Evidencia | Estado |
|---|---|---|
| Proveedor sin costo (Gemini gratuito, sin facturación) | Decisión D-01 en `spec.md` y `memoria.md` | ✅ |
| Modelo vigente para cuentas nuevas | Prueba real del formato con `gemini-3.5-flash-lite` (200, JSON válido) | ✅ |
| Clave en SSM como `SecureString` | `/virgo/prod/Gemini/ApiKey` | ✅ |
| Revisión del PR por el equipo | PR hacia `develop` | ⏳ |

## 2. Criterios de aceptación

| CA | Evidencia | Estado |
|---|---|---|
| CA-01 Apagado por defecto | `AiTests.DisabledAssistantNeverCallsTheProvider` y `DisabledAssistantAnswers503` | ✅ |
| CA-02 Límite por persona | `AiTests.LimiterCountsPerUserAndGlobally` y `LimitsStopBeforeTheProvider` | ✅ |
| CA-03 Respuesta real | Humo en producción tras activar | ⏳ |
| CA-04 Datos personales reemplazados | `AiTests.RedactorRemovesContactDataButKeepsEventNumbers` y `AssistantSendsEventContextWithoutPersonalData` | ✅ |
| CA-05 Errores por campo | `AiTests.AssistantValidatesByField` e `InvalidIdeasRequestIsRejectedByField` | ✅ |
