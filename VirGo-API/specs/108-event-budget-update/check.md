# Check 108 — PATCH presupuesto de evento

| Verificación | Evidencia | Estado |
|---|---|---|
| CA-01..07 | pendiente | ⏳ |
| Contrato PR #54: `budgetPlan`, `externalPayments`, PATCH parcial, GET ambos | cotejado en spec/plan | ✅ |
| Configuración omite propiedades default null (`encodeDefaults=false`) | revisión de `NetworkClientFactory` y defaults oficiales | ✅ |
| Test de wire para omisión y PATCH parcial | pendiente | ⏳ |
| Campo ausente/null = no-op; empty map/list = clear | requisito documentado; prueba del handler/API pendiente | ⏳ |
| Límites 12 categorías/40 caracteres/150, enums, Decimal128/schema | pruebas por ejecutar | ⏳ |
| Unit/integration/security/contract | pendiente | ⏳ |
| Mutation/schema/smoke | pendiente | ⏳ |
| CI/PR/memoria/despliegue | pendiente | ⏳ |

Etapa de especificación: sin pruebas de implementación ejecutadas.
