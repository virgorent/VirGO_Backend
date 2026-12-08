# Tareas 110 — Elegibilidad de reseña

| ID | Tarea | Depende de | Verificación | Estado |
|---|---|---|---|---|
| T1101 | Inspeccionar Review DTO/repo, DB unique index y booking state transitions | 010,009 | trazabilidad de campos | Pendiente |
| T1102 | Acordar estado/fecha de booking elegible; bloquear sin decisión | T1101 | decisión registrada | Pendiente |
| T1103 | Validar author token, destino y relación booking antes de escritura | T1102 | unit/integration negativos | Pendiente |
| T1104 | Manejar duplicado concurrente y response RFC9457 sin filtrar | T1103 | race/security test | Pendiente |
| T1105 | Definir/calcular aggregate rating consistente y regla provider verified | T1101 | arquitectura + integration | Pendiente |
| T1106 | Añadir suites review, OpenAPI/schema y completar check | T1104–T1105 | CI | Pendiente |
