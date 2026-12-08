"""Fails unless every current-run Redis integration test is present exactly once and Passed.

Usage: python tools/assert_redis_tests.py <results_dir>

The caller must pass the results directory reserved for the current test run.
Every TRX under that directory is parsed. Any malformed TRX, missing TRX,
missing test, duplicate test result, empty TRX, or non-Passed outcome fails the gate.
"""
import glob
import os
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}

TARGETS = (
    "VirGo.IntegrationTests.RedisCacheTests.SecondCatalogReadComesFromRedis",
    "VirGo.IntegrationTests.RedisCacheTests.EditingAVenueRefreshesTheCatalogInRedis",
    "VirGo.IntegrationTests.RedisCacheTests.ValuesSurviveTheRoundTripThroughRedis",
)


def find_trx_files(root):
    if not os.path.isdir(root):
        return []
    return sorted(glob.glob(os.path.join(root, "**", "*.trx"), recursive=True))


def find_results(trx_files):
    matches = {target: [] for target in TARGETS}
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
            test_name = result.get("testName")
            if test_name in matches:
                matches[test_name].append((trx, result.get("outcome") or "UNKNOWN"))
    return matches, invalid, total_results


def report_matches(matches):
    for target in TARGETS:
        if len(matches[target]) == 1:
            for path, outcome in matches[target]:
                print(f"{target}: outcome={outcome} archivo={os.path.relpath(path)}")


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

    missing = [target for target in TARGETS if not matches[target]]
    duplicates = [target for target in TARGETS if len(matches[target]) > 1]
    failed = [
        target
        for target in TARGETS
        if len(matches[target]) == 1 and matches[target][0][1] != "Passed"
    ]

    if missing:
        for target in missing:
            print(f"::error::No se encontro {target} en los TRX actuales.")
        return 1

    if duplicates:
        for target in duplicates:
            print(f"::error::Se encontraron {len(matches[target])} coincidencias de {target}; se exige exactamente una.")
            for path, outcome in matches[target]:
                print(f"  outcome={outcome} archivo={os.path.relpath(path)}")
        return 1

    if failed:
        for target in failed:
            path, outcome = matches[target][0]
            print(f"::error::{target} no tiene outcome Passed (outcome={outcome}, archivo={os.path.relpath(path)}).")
        return 1

    report_matches(matches)
    print("RedisCacheTests: 3/3 PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
