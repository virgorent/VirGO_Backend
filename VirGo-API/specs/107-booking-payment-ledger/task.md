# Tareas 107 — Ledger sandbox de pagos

| ID | Tarea | Depende de | Verificación | Estado |
|---|---|---|---|---|
| T1071 | Confirmar contrato payment schema, persistencia y paymentId max length | 010 | schema check | Pendiente |
| T1072 | Cerrar compatibilidad del request: prohibir status/paidAt autoritativos | T1071 | contrato móvil y OpenAPI | Pendiente |
| T1073 | Implementar solo registro pending con ownership y amount decimal | T1072 | unit/integration | Pendiente |
| T1074 | Hacer replay paymentId idempotente y conflict si cambia payload | T1073 | pruebas repetición y carrera | Pendiente |
| T1075 | Probar saldo, estado booking y no reservar date en pending | T1074 | integration + DB schema | Pendiente |
| T1076 | Seguridad/contrato/check con evidencia; documentar gateway fuera | T1075 | CI y OpenAPI | Pendiente |
