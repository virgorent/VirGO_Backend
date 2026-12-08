"""Fails unless exactly one current-run TRX contains the MongoDB test as Passed.

Usage: python tools/assert_mongo_test.py <results_dir>

The caller must pass the results directory reserved for the current test run.
Every TRX under that directory is parsed. Any malformed TRX, missing TRX,
missing test, duplicate test result, or non-Passed outcome fails the gate.
"""
import glob
import os
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
NAMESPACE = "VirGo.DatabaseTests"
CLASS_AND_METHOD = "MongoAccountEraserReplicaSetTests.ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating"
TARGET = f"{NAMESPACE}.{CLASS_AND_METHOD}"


def find_trx_files(root):
    if not os.path.isdir(root):
        return []
    return sorted(glob.glob(os.path.join(root, "**", "*.trx"), recursive=True))


def find_results(trx_files):
    matches = []
    invalid = []
    total_results = 0
    for trx in trx_files:
        try:
            document = ET.parse(trx).getroot()
        except ET.ParseError as error:
            invalid.append((trx, error))
            continue
        results = list(document.iterfind(".//t:UnitTestResult", NS))
        total_results += len(results)
        for result in results:
            if result.get("testName") == TARGET:
                matches.append((trx, result.get("outcome") or "UNKNOWN"))
    return matches, invalid, total_results


def main():
    if len(sys.argv) < 2:
        print("::error::Debe indicar el directorio de resultados de la ejecucion actual.")
        return 1

    root = sys.argv[1]
    trx_files = find_trx_files(root)
    if not trx_files:
        print(f"::error::No se encontraron TRX para la ejecucion actual bajo {root}.")
        return 1

    matches, invalid, total_results = find_results(trx_files)
    if invalid:
        for path, error in invalid:
            print(f"::error::TRX invalido: {os.path.relpath(path)} ({error}).")
        return 1

    if total_results == 0:
        print(f"::error::Los TRX bajo {root} no contienen resultados.")
        return 1

    if not matches:
        print(f"::error::No se encontro exactamente {TARGET} en los TRX actuales.")
        return 1

    if len(matches) > 1:
        print(f"::error::Se encontraron {len(matches)} coincidencias de {TARGET}; se exige exactamente una.")
        for path, outcome in matches:
            print(f"  outcome={outcome} archivo={os.path.relpath(path)}")
        return 1

    path, outcome = matches[0]
    print(f"{TARGET}: outcome={outcome} archivo={os.path.relpath(path)}")
    if outcome != "Passed":
        print(f"::error::{TARGET} no tiene outcome Passed.")
        return 1

    print(f"{TARGET}: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
