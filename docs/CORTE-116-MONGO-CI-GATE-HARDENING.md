# CORTE 116 - Endurecimiento del gate TRX y del reporte de CI

Fecha: 2026-12-07

## 1. Base y alcance

- Base: `42d256f5c744e64c5d5509a4d5ddcdba93613083`.
- Worktree: `C:\Users\Lobo\AppData\Local\Temp\opencode\virgo-114-mongo-ci`.
- Rama: `feat/114-mongo-replica-ci`.
- Worktree original `C:\Users\Lobo\virgo\virGO_App`: no modificado.
- No se usó producción, Atlas, AWS, la base `virgo` ni credenciales reales.
- No se hizo commit, push, PR, merge ni deploy.
- Objetivo: corregir los hallazgos del Corte 115 sin cambiar el diseño general del MongoDB efímero del Corte 114.

## 2. Hallazgos corregidos

| Hallazgo del Corte 115 | Corrección |
|---|---|
| El gate aceptaba múltiples coincidencias o un `Passed` antiguo | Exige exactamente una coincidencia y falla si hay duplicados |
| XML inválido se ignoraba | Cualquier TRX malformado bajo el directorio actual falla con `::error::` |
| Coincidencia por sufijo permitía falsos positivos | Se eliminó `endswith`; se compara el nombre fully qualified exacto |
| Faltaban pruebas de casos negativos | Se cubren sin TRX, XML inválido, duplicados, namespace distinto, nombre parcial y outcomes no exitosos |
| El reporte sobrescribía resultados duplicados | Los resultados se conservan en listas; un `Failed` no desaparece por un `Passed` posterior |
| El reporte no distinguía bien omitidas y no ejecutadas | Se cuentan por separado `Skipped`, `NotExecuted` y otros |
| El workflow podía leer TRX de ejecuciones anteriores | Se usa un directorio exclusivo de la ejecución actual y se limpia antes de ejecutar |
| `__pycache__` no estaba cubierto | Se agregó al `.gitignore` de la API |

## 3. Gate TRX

Archivo: `VirGo-API/tools/assert_mongo_test.py`.

Target exacto:

```text
VirGo.DatabaseTests.MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating
```

Comportamiento:

- Sin argumento de directorio: falla.
- Sin TRX bajo el directorio recibido: falla.
- Con un TRX que no se puede parsear: falla e informa el archivo.
- Con TRX válidos pero sin resultados: falla.
- Sin coincidencia exacta del target: falla.
- Con más de una coincidencia, en el mismo TRX o en TRX distintos: falla e informa cada archivo y outcome.
- Con una coincidencia y outcome distinto de `Passed`: falla.
- Con exactamente una coincidencia `Passed`: retorna `0` e imprime `PASS`.

El directorio es obligatorio; el workflow le pasa el directorio reservado para la ejecución actual.

## 4. Reporte de pruebas

Archivo: `VirGo-API/tools/test_report.py`.

- `load_results` conserva todos los resultados como tuplas, incluyendo nombres repetidos.
- `counts` separa `Passed`, `Failed`, `Skipped`, `NotExecuted` y otros.
- Un resultado `Failed` se muestra siempre en la sección de fallos aunque después exista un `Passed` con el mismo nombre.
- Si hay `Skipped` o `NotExecuted`, el estado general indica resultados incompletos y no declara que todas las pruebas pasaron.
- Si hay outcomes desconocidos, se muestran como otros y no cuentan como aprobados.
- Se conserva el CLI `python tools/test_report.py [root]` y el formato Markdown para el step summary.

## 5. Cambios en el workflow

Archivo: `.github/workflows/api-ci.yml`.

- `Start MongoDB replica set` elimina un contenedor previo con el mismo nombre antes de arrancar el nuevo.
- `Prepare Database results` limpia y crea `tests/VirGo.DatabaseTests/TestResults/current`.
- `Database tests` escribe los TRX actuales en ese directorio con `--results-directory`.
- `Assert Mongo replica test passed` lee únicamente `tests/VirGo.DatabaseTests/TestResults/current`.
- El gate conserva `if: always()` para fallar si la prueba no dejó evidencia, incluso cuando un paso anterior falló.

Fragmento representativo:

```yaml
      - name: Prepare Database results
        shell: bash
        run: |
          rm -rf tests/VirGo.DatabaseTests/TestResults/current
          mkdir -p tests/VirGo.DatabaseTests/TestResults/current
      - name: Database tests
        env:
          VIRGO_MONGO_REPLICA_URI: mongodb://127.0.0.1:27018/?replicaSet=rs0
        run: dotnet test tests/VirGo.DatabaseTests -c Release --no-build --results-directory tests/VirGo.DatabaseTests/TestResults/current --logger trx --settings coverage.runsettings --collect "XPlat Code Coverage"
      - name: Assert Mongo replica test passed
        if: always()
        run: python tools/assert_mongo_test.py tests/VirGo.DatabaseTests/TestResults/current
```

## 6. Archivos modificados y creados

Modificados:

- `.github/workflows/api-ci.yml`
- `VirGo-API/tools/test_report.py`
- `VirGo-API/.gitignore`

Creados:

- `VirGo-API/tools/assert_mongo_test.py`
- `VirGo-API/tools/tests/test_assert_mongo_test.py`
- `VirGo-API/tools/tests/test_test_report.py`
- `docs/CORTE-116-MONGO-CI-GATE-HARDENING.md`

No se modificaron archivos C#, el modelo de datos, workflows de release ni configuraciones de producción.

## 7. Validaciones ejecutadas

### Pruebas Python

```text
python -m unittest discover -s tools/tests -p "test_*.py" -v
```

Resultado: `Ran 28 tests in 0.153s - OK`.

Cobertura:

- 18 pruebas del gate;
- 10 pruebas del reporte.

### Gate contra el TRX real del Corte 114

```text
python tools/assert_mongo_test.py tests
```

Resultado:

```text
VirGo.DatabaseTests.MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating: outcome=Passed archivo=tests\VirGo.DatabaseTests\TestResults\Lobo_ESAU_2026-12-07_14_05_10_net10.0.trx
VirGo.DatabaseTests.MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating: PASS
```

### Gate sin argumento

```text
python tools/assert_mongo_test.py
```

Resultado: exit code `1` con `::error::Debe indicar el directorio de resultados de la ejecucion actual.`.

### Gate sin el directorio actual

```text
python tools/assert_mongo_test.py tests/VirGo.DatabaseTests/TestResults/current
```

Resultado: exit code `1` con `::error::No se encontraron TRX para la ejecucion actual...`. Confirma el fallo cerrado cuando no hay evidencia de la ejecución actual.

### Reporte real

```text
python tools/test_report.py tests
```

Resultado: `102 de 102` pruebas aprobadas; `0` fallidas; `0` Skipped; `0` NotExecuted.

### Validación de sintaxis

- `python -m py_compile` para gate, reporte y pruebas: `PASS`.
- YAML con `npx --yes yaml valid`: `PASS`.
- `git diff --check`: sin errores de whitespace; solo la advertencia esperada de LF/CRLF en `test_report.py`.

## 8. Estado de validación

| Validación | Estado |
|---|---|
| Pruebas Python | PASS (28/28) |
| Gate con TRX real | PASS |
| Gate sin TRX actuales | PASS (falla cerrado) |
| Reporte real | PASS |
| Sintaxis Python | PASS |
| Parseo YAML | PASS |
| `git diff --check` | PASS con advertencia LF/CRLF |
| Docker real del workflow | NO EJECUTADO |
| GitHub Actions | NO EJECUTADO |

Docker client disponible (`27.4.0`), pero el servidor no está activo:

```text
error during connect: open //./pipe/dockerDesktopLinuxEngine: The system cannot find the file specified.
```

Por eso no se declara PASS la ruta Docker. Tampoco se ejecutó GitHub Actions porque no se hizo push.

## 9. Riesgos y limitaciones

- La imagen `mongo:8.0.38` sigue usando un tag concreto pero potencialmente mutable; fijar digest queda como mejora pendiente.
- Los bucles de espera mantienen 30 intentos de 1 segundo; un runner muy lento podría requerir más margen.
- El gate depende del nombre fully qualified de la prueba; si se renombra, hay que actualizar `TARGET` y las pruebas.
- El reporte local puede incluir TRX históricos si se ejecuta sobre un árbol con resultados antiguos; en CI el checkout es limpio y el gate solo lee el directorio actual.
- El informe del Corte 114 queda como registro histórico; su descripción del gate por sufijo ya no representa el comportamiento actual.
- No se ejecutó la suite completa de todos los proyectos ni el workflow real de GitHub Actions.

## 10. Dictamen

- **GO** para publicar el PR y dejar que el workflow real de GitHub Actions valide la ruta Docker.
- **NO-GO** para declarar CI verde o cierre definitivo hasta que el job `api-build-test` se ejecute en Actions y el gate pase contra el TRX de esa ejecución.

## 11. Confirmación

- No se hizo commit.
- No se hizo push.
- No se creó ni fusionó PR.
- No se hizo merge ni deploy.
- No se tocó producción, Atlas ni la base `virgo`.
- El worktree original permanece sin cambios de este corte.
- No se inició MongoDB local en este corte; el puerto `27018` permanece sin listener.
