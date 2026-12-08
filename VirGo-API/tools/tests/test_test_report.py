import importlib.util
import tempfile
import unittest
from pathlib import Path

MODULE_PATH = Path(__file__).resolve().parents[1] / "test_report.py"
SPEC = importlib.util.spec_from_file_location("test_report", MODULE_PATH)
test_report = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(test_report)


def entry(name, outcome):
    return name, outcome, 0.1, ""


def render_entries(entries):
    return test_report.render_report(
        {"VirGo.UnitTests": [entry(name, outcome) for name, outcome in entries]},
        {},
    )


def render(outcomes):
    return render_entries([(f"test_{index}", outcome) for index, outcome in enumerate(outcomes)])


class RenderReportTests(unittest.TestCase):
    def test_all_passed(self):
        text = render(["Passed", "Passed"])
        self.assertIn("Todas las pruebas pasaron", text)
        self.assertIn("**2 de 2** pruebas aprobadas; **0** fallidas; **0** Skipped; **0** NotExecuted.", text)
        self.assertNotIn("Resultados incompletos", text)

    def test_one_failed(self):
        text = render(["Passed", "Failed"])
        self.assertIn("1 prueba(s) fallaron", text)
        self.assertIn("**1 de 2** pruebas aprobadas; **1** fallidas; **0** Skipped; **0** NotExecuted.", text)
        self.assertNotIn("Todas las pruebas pasaron", text)

    def test_one_skipped(self):
        text = render(["Passed", "Skipped"])
        self.assertIn("Resultados incompletos: 1 Skipped", text)
        self.assertIn("**1 de 2** pruebas aprobadas; **0** fallidas; **1** Skipped; **0** NotExecuted.", text)
        self.assertIn("Las pruebas Skipped, NotExecuted u otros no cuentan como aprobadas.", text)
        self.assertNotIn("Todas las pruebas pasaron", text)

    def test_one_not_executed(self):
        text = render(["NotExecuted"])
        self.assertIn("Resultados incompletos: 1 NotExecuted", text)
        self.assertIn("**0 de 1** pruebas aprobadas; **0** fallidas; **0** Skipped; **1** NotExecuted.", text)
        self.assertIn("Las pruebas Skipped, NotExecuted u otros no cuentan como aprobadas.", text)
        self.assertNotIn("Todas las pruebas pasaron", text)

    def test_failed_and_skipped(self):
        text = render(["Passed", "Failed", "Skipped"])
        self.assertIn("1 prueba(s) fallaron", text)
        self.assertIn("**1 de 3** pruebas aprobadas; **1** fallidas; **1** Skipped; **0** NotExecuted.", text)
        self.assertNotIn("Todas las pruebas pasaron", text)

    def test_skipped_and_not_executed(self):
        text = render(["Skipped", "NotExecuted"])
        self.assertIn("Resultados incompletos: 1 Skipped y 1 NotExecuted", text)
        self.assertIn("**0 de 2** pruebas aprobadas; **0** fallidas; **1** Skipped; **1** NotExecuted.", text)

    def test_unknown_outcome(self):
        text = render(["Inconclusive"])
        self.assertIn("1 prueba(s) con resultado no concluyente", text)
        self.assertIn("**0 de 1** pruebas aprobadas; **0** fallidas; **0** Skipped; **0** NotExecuted; **1** otros.", text)
        self.assertNotIn("Todas las pruebas pasaron", text)

    def test_duplicate_failed_and_passed(self):
        text = render_entries([("same", "Failed"), ("same", "Passed")])
        self.assertIn("1 prueba(s) fallaron", text)
        self.assertIn("**1 de 2** pruebas aprobadas; **1** fallidas; **0** Skipped; **0** NotExecuted.", text)
        self.assertIn("### Pruebas que fallaron", text)
        self.assertIn("`same`", text)
        self.assertNotIn("Todas las pruebas pasaron", text)

    def test_duplicate_passed_names(self):
        text = render_entries([("same", "Passed"), ("same", "Passed")])
        self.assertIn("Todas las pruebas pasaron", text)
        self.assertIn("**2 de 2** pruebas aprobadas; **0** fallidas; **0** Skipped; **0** NotExecuted.", text)

    def test_load_results_from_trx(self):
        with tempfile.TemporaryDirectory() as root:
            trx = Path(root) / "VirGo.UnitTests" / "TestResults" / "result.trx"
            trx.parent.mkdir(parents=True)
            trx.write_text(
                '<?xml version="1.0" encoding="utf-8"?>'
                '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
                '<Results>'
                '<UnitTestResult testName="same" outcome="Failed" duration="0:0:0.1000000"/>'
                '<UnitTestResult testName="same" outcome="Passed" duration="0:0:0.2000000"/>'
                '</Results></TestRun>',
                encoding="utf-8",
            )
            results = test_report.load_results(root)
            self.assertEqual(
                [("same", "Failed", 0.1, ""), ("same", "Passed", 0.2, "")],
                results["VirGo.UnitTests"],
            )


if __name__ == "__main__":
    unittest.main()
