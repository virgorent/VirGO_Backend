# Plan 110 — Elegibilidad de reseñas

## Constitution Check
Sin endpoint/schema nuevo; no confiar authorId, aplicar index único existente, errors RFC9457, tests focused. Política de booking terminado/rating aggregate es gate parcial; implementar de forma que no publique reseña no elegible.

## Secuencia
1. Revisar DTO actual, schema, review repository y booking states.
2. Confirmar que venue booking pertenece a usuario, venue y tiene estado/fecha aprobados.
3. Aplicar ownership + duplicate handling con unique constraint como garantía concurrente.
4. Definir estrategia coherente de ratings: cálculo en lectura o update sin desincronizar; no dual-write no atómico.
5. Evitar marcar provider reviews verified sin entidad de relación elegible.
6. Probar unit/integration/security/contract/schema; añadir dedicated review tests.
