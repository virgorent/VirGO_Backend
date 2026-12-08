# CORTE 114 - MongoDB efímero con replica set en CI

Fecha: 2026-12-07

## 1. Base y alcance

- SHA de `origin/develop` usado como base: `42d256f5c744e64c5d5509a4d5ddcdba93613083`.
- Se confirmó que el merge del PR #98 es ancestro de esa base.
- El worktree original `C:\Users\Lobo\virgo\virGO_App` no fue modificado.
- No se usó producción, Atlas, la base `virgo`, AWS ni credenciales reales.
- No se hizo commit, push, PR, merge ni deploy.

## 2. Rama y worktree

- Worktree: `C:\Users\Lobo\AppData\Local\Temp\opencode\virgo-114-mongo-ci`
- Rama: `feat/114-mongo-replica-ci`
- HEAD inicial: `42d256f5c744e64c5d5509a4d5ddcdba93613083`
- Worktree limpio al inicio; los únicos cambios finales son los archivos de este corte.

## 3. Diseño del MongoDB efímero

El job `api-build-test` levanta un MongoDB 8 local al runner mediante Docker:

- Imagen: `mongo:8.0.38`.
- Contenedor: `virgo-mongo-rs`.
- Puerto: `27018`, publicado solo en loopback: `127.0.0.1:27018:27018`.
- Argumentos: `--replSet rs0 --bind_ip_all --port 27018`.
- Se espera a que `db.runCommand({ ping: 1 }).ok` responda antes de iniciar el replica set.
- Se ejecuta `rs.initiate` con el miembro `127.0.0.1:27018`.
- Se espera a que `db.hello().isWritablePrimary` sea `true`.
- `Database tests` recibe una URI local sin credenciales mediante `VIRGO_MONGO_REPLICA_URI`; se eliminó la dependencia de `${{ secrets.VIRGO_MONGO_REPLICA_URI }}`.
- Un gate con `if: always()` verifica el TRX y exige que la prueba de `MongoAccountEraser` tenga outcome exactamente `Passed`.
- Un paso final con `if: always()` elimina el contenedor, incluso si fallan pasos anteriores.

## 4. Archivos modificados y creados

Modificados:

- `.github/workflows/api-ci.yml`
- `VirGo-API/tools/test_report.py`

Creados:

- `VirGo-API/tools/assert_mongo_test.py`
- `VirGo-API/tools/tests/test_assert_mongo_test.py`
- `VirGo-API/tools/tests/test_test_report.py`
- `docs/CORTE-114-MONGO-REPLICA-CI-IMPLEMENTATION.md`

No se modificaron archivos de producción, C#, base de datos ni workflows de release.

## 5. Pasos nuevos en `api-ci.yml`

Los pasos se insertaron después de `Contract tests`:

1. `Report tool unit tests` ejecuta las pruebas Python del reporte y del gate.
2. `Start MongoDB replica set` levanta y prepara el replica set.
3. `Database tests` usa la URI local del replica set.
4. `Assert Mongo replica test passed` valida el TRX.
5. `Stop MongoDB replica set` limpia el contenedor al final.

Fragmento representativo:

```yaml
      - name: Report tool unit tests
        run: python -m unittest discover -s tools/tests -p "test_*.py"
      - name: Start MongoDB replica set
        shell: bash
        run: |
          set -euo pipefail
          docker run -d --name virgo-mongo-rs \
            -p 127.0.0.1:27018:27018 \
            mongo:8.0.38 --replSet rs0 --bind_ip_all --port 27018
          # ping, rs.initiate y espera de primary
      - name: Database tests
        env:
          VIRGO_MONGO_REPLICA_URI: mongodb://127.0.0.1:27018/?replicaSet=rs0
        run: dotnet test tests/VirGo.DatabaseTests -c Release --no-build --logger trx --settings coverage.runsettings --collect "XPlat Code Coverage"
      - name: Assert Mongo replica test passed
        if: always()
        run: python tools/assert_mongo_test.py tests
      - name: Stop MongoDB replica set
        if: always()
        shell: bash
        run: docker rm -f virgo-mongo-rs >/dev/null 2>&1 || true
```

El gate busca el nombre fully qualified del TRX y acepta coincidencia exacta o sufijo:

`MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating`

Si no encuentra el test, o si el outcome no es exactamente `Passed`, falla con `::error::`. Esto evita que `Skipped`, `NotExecuted`, `Failed` u otro resultado pasen como verde.

## 6. Comandos ejecutados y resultados

### Validación estática del workflow

- Parseo YAML con PyYAML: `PASS`.
- Comprobación de sintaxis Bash de los scripts extraídos con Git Bash: `PASS`.
- Comprobaciones de seguridad del workflow:
  - sin `secrets.VIRGO_MONGO_REPLICA_URI`;
  - sin `mongodb+srv`;
  - sin Atlas/producción;
  - sin `--network host` en los pasos nuevos;
  - URI limitada a loopback.

### Pruebas Python

```text
python -m unittest discover -s tools/tests -p "test_*.py" -v
```

Resultado: `Ran 12 tests in 0.102s - OK`.

Cobertura funcional de las pruebas:

- reporte con todas aprobadas;
- una fallida;
- una omitida;
- una no ejecutada;
- combinación fallida + omitida;
- carga de resultados desde TRX;
- gate con Passed, Passed fully qualified, Failed, NotExecuted, Skipped y test ausente.

### Build

```text
dotnet build VirGo.slnx -c Release -warnaserror
```

Resultado: `0 Advertencia(s)`, `0 Errores`, `Compilación correcta`.

### Validación nativa del replica set

Como Docker no está disponible en el entorno local, se validó el comportamiento equivalente con MongoDB 8 nativo en el puerto `27018`:

- replica set `rs0` iniciado;
- `db.hello().isWritablePrimary` confirmado;
- ejecución de `VirGo.DatabaseTests` contra la URI local.

Resultado:

```text
Correctas! - Con error: 0, Superado: 102, Omitido: 0, Total: 102
```

## 7. Evidencia de `MongoAccountEraser`

TRX generado:

`VirGo-API/tests/VirGo.DatabaseTests/TestResults/Lobo_ESAU_2026-12-07_14_05_10_net10.0.trx`

El TRX registra:

```text
VirGo.DatabaseTests.MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating
outcome=Passed
```

El gate leyó ese TRX real y devolvió:

```text
MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating: PASS
```

También se ejecutó el reporte real:

```text
python tools/test_report.py tests
```

Resultado: `102 de 102` pruebas aprobadas, `0` fallidas, `0` omitidas.

## 8. Estado de validación

| Validación | Estado |
|---|---|
| Parseo YAML | PASS |
| Sintaxis Bash | PASS |
| Pruebas Python | PASS |
| Build .NET con `-warnaserror` | PASS |
| Replica set MongoDB nativo local | PASS |
| `VirGo.DatabaseTests` | PASS (102/102) |
| Test `MongoAccountEraser` | PASS |
| Gate TRX | PASS |
| Reporte Markdown real | PASS |
| Arranque Docker real del workflow | NO EJECUTADO |
| Ejecución de GitHub Actions de la rama | NO EJECUTADO |

La ruta Docker no se declara PASS porque Docker no está disponible localmente. La ruta nativa equivalente sí se validó. La ejecución real del workflow queda pendiente hasta que exista un push autorizado y un runner de GitHub Actions.

## 9. Riesgos y limitaciones

- El tag `mongo:8.0.38` es concreto, pero un tag de Docker Hub puede ser mutable; si se requiere reproducibilidad estricta, fijar digest.
- El paso Docker no se probó localmente; solo se validó su sintaxis y el comportamiento equivalente nativo.
- Los bucles de espera usan 30 intentos de 1 segundo; un runner muy lento podría necesitar más margen.
- El gate depende del nombre de la prueba. Si se renombra, hay que actualizar el `TARGET` y las pruebas Python.
- El gate es deliberadamente estricto: si el test no aparece o no queda `Passed`, el job falla.
- El reporte ahora distingue `Skipped`/`NotExecuted` y no las cuenta como aprobadas; esto corrige el falso verde anterior.
- No se ejecutó la suite completa de todos los proyectos contra Mongo; se ejecutaron `VirGo.DatabaseTests`, las pruebas Python y el build completo.

## 10. Confirmación

- No se hizo commit.
- No se hizo push.
- No se creó ni fusionó PR.
- No se hizo merge.
- No se hizo deploy.
- No se tocó producción, Atlas ni la base `virgo`.
- El worktree original permanece sin cambios de este corte.
- El MongoDB local usado para la validación nativa fue detenido y el puerto `27018` quedó sin listener.
