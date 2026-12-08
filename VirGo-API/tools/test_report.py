"""Builds a Markdown test report from the .trx and Cobertura files under tests/.

Usage: python tools/test_report.py [tests_dir]
Prints Markdown to stdout; CI appends it to $GITHUB_STEP_SUMMARY.
"""
import glob
import os
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
KINDS = {
    "VirGo.UnitTests": "Unitarias",
    "VirGo.IntegrationTests": "Integración",
    "VirGo.SecurityTests": "Seguridad",
    "VirGo.ContractTests": "Contrato",
    "VirGo.DatabaseTests": "Base de datos",
    "VirGo.PerformanceTests": "Rendimiento",
    "VirGo.ArchitectureTests": "Arquitectura",
}
ICON = {"Passed": "✅", "Failed": "❌", "NotExecuted": "⏭️", "Skipped": "⏭️"}


def project_of(path):
    parts = os.path.normpath(path).split(os.sep)
    return next((p for p in parts if p.startswith("VirGo.") and p.endswith("Tests")), "otros")


def seconds(duration):
    h, m, s = (duration or "0:0:0").split(":")
    return int(h) * 3600 + int(m) * 60 + float(s)


def load_results(root):
    results = {}
    for trx in glob.glob(os.path.join(root, "**", "*.trx"), recursive=True):
        tests = results.setdefault(project_of(trx), [])
        for r in ET.parse(trx).getroot().iterfind(".//t:UnitTestResult", NS):
            message = r.find(".//t:ErrorInfo/t:Message", NS)
            tests.append((
                r.get("testName") or "UNKNOWN",
                r.get("outcome") or "UNKNOWN",
                seconds(r.get("duration")),
                message.text if message is not None else "",
            ))
    return results


def load_coverage(root):
    coverage = {}
    for cov in glob.glob(os.path.join(root, "**", "coverage.cobertura.xml"), recursive=True):
        rate = ET.parse(cov).getroot().get("line-rate")
        if rate is not None:
            coverage[project_of(cov)] = max(coverage.get(project_of(cov), 0.0), float(rate) * 100)
    return coverage


def counts(tests):
    outcomes = [outcome for _, outcome, _, _ in tests]
    passed = outcomes.count("Passed")
    failed = outcomes.count("Failed")
    skipped = outcomes.count("Skipped")
    not_executed = outcomes.count("NotExecuted")
    other = len(outcomes) - passed - failed - skipped - not_executed
    return len(outcomes), passed, failed, skipped, not_executed, other


def overall_status(failed, skipped, not_executed, other):
    if failed:
        return f"❌ {failed} prueba(s) fallaron"
    if skipped or not_executed:
        parts = []
        if skipped:
            parts.append(f"{skipped} Skipped")
        if not_executed:
            parts.append(f"{not_executed} NotExecuted")
        return f"⏭️ Resultados incompletos: {' y '.join(parts)}"
    if other:
        return f"⚠️ {other} prueba(s) con resultado no concluyente"
    return "✅ Todas las pruebas pasaron"


def render_report(results, coverage):
    if not results:
        return "## Pruebas\n\nNo se encontraron resultados (.trx)."

    total = sum(len(t) for t in results.values())
    totals = [counts(t) for t in results.values()]
    passed = sum(item[1] for item in totals)
    failed = sum(item[2] for item in totals)
    skipped = sum(item[3] for item in totals)
    not_executed = sum(item[4] for item in totals)
    other = sum(item[5] for item in totals)
    status = overall_status(failed, skipped, not_executed, other)
    summary = f"**{passed} de {total}** pruebas aprobadas; **{failed}** fallidas; **{skipped}** Skipped; **{not_executed}** NotExecuted."
    if other:
        summary = f"{summary[:-1]}; **{other}** otros."

    out = [f"## Pruebas de la API: {status}", "", summary, ""]
    out += ["| Tipo | Proyecto | Total | ✅ | ❌ | ⏭️ Skipped | ⏭️ NotExec | ? | Tiempo | Cobertura de líneas |", "|---|---|---|---|---|---|---|---|---|---|"]
    order = sorted(results, key=lambda p: list(KINDS).index(p) if p in KINDS else 99)
    for p in order:
        t = results[p]
        project_total, project_passed, project_failed, project_skipped, project_not_executed, project_other = counts(t)
        secs = sum(d for _, _, d, _ in t)
        cov = f"{coverage[p]:.1f} %" if coverage.get(p) else "—"
        out.append(
            f"| {KINDS.get(p, p)} | `{p}` | {project_total} | {project_passed} | {project_failed} | "
            f"{project_skipped} | {project_not_executed} | {project_other} | {secs:.1f} s | {cov} |"
        )
    out += ["", "La cobertura es el porcentaje de líneas de la API que ejecuta cada proyecto por separado. "
            "Las pruebas de base de datos validan el catálogo JSON de `db/schema/` y ejecutan la prueba real de "
            "`MongoAccountEraser` cuando el replica set de CI está disponible.", ""]
    if skipped or not_executed or other:
        out += ["Las pruebas Skipped, NotExecuted u otros no cuentan como aprobadas.", ""]
    if failed:
        out += ["### Pruebas que fallaron", ""]
        for p in order:
            for name, o, _, msg in sorted(results[p], key=lambda item: item[0]):
                if o == "Failed":
                    out.append(f"- ❌ `{name}`: {(msg or '').strip().splitlines()[0][:300] if msg else ''}")
        out.append("")
    out += ["### Detalle de cada prueba", ""]
    for p in order:
        t = results[p]
        out += [f"<details><summary>{KINDS.get(p, p)} ({len(t)})</summary>", "", "| | Prueba | Tiempo |", "|---|---|---|"]
        for name, o, d, _ in sorted(t, key=lambda item: item[0]):
            out.append(f"| {ICON.get(o, o)} | `{name}` | {d * 1000:.0f} ms |")
        out += ["", "</details>", ""]
    return "\n".join(out)


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else "tests"
    results = load_results(root)
    coverage = load_coverage(root)
    sys.stdout.reconfigure(encoding="utf-8")
    print(render_report(results, coverage))


if __name__ == "__main__":
    main()
