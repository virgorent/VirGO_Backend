# Tareas 108 — PATCH presupuesto de evento

| ID | Tarea | Depende de | Verificación | Estado |
|---|---|---|---|---|
| T1081 | Cotejar DTO/event schema y capturar JSON wire de propiedades null de `EventFinanceRequestDto` | 010, PR #54 | request/response/omitted-null acordado | Pendiente |
| T1082 | Implementar PATCH parcial de `budgetPlan`/`externalPayments` y semántica de vacío | T1081 | unit merge/replace | Pendiente |
| T1083 | Aplicar authorization client + ownership y denegar colaborador sin permiso | T1081 | pruebas autorización | Pendiente |
| T1084 | Validar límite 12/40 chars, monto, concepto y status con límites de schema | T1082 | casos frontera documentados | Pendiente |
| T1085 | Probar GET/PATCH, serialización y schema; OpenAPI/contrato contra PR #54 | T1082–T1084 | suites CI | Pendiente |
