import contextlib
import importlib.util
import io
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

MODULE_PATH = Path(__file__).resolve().parents[1] / "assert_mongo_test.py"
SPEC = importlib.util.spec_from_file_location("assert_mongo_test", MODULE_PATH)
assert_mongo_test = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(assert_mongo_test)


def write_trx(root, outcomes, test_name=assert_mongo_test.TARGET, filename="result.trx"):
    if isinstance(outcomes, str):
        outcomes = [outcomes]
    trx = Path(root) / "TestResults" / filename
    trx.parent.mkdir(parents=True, exist_ok=True)
    results = "".join(
        f'<UnitTestResult testName="{test_name}" outcome="{outcome}" duration="0:0:0.1000000"/>'
        for outcome in outcomes
    )
    trx.write_text(
        '<?xml version="1.0" encoding="utf-8"?>'
        '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
        f"<Results>{results}</Results></TestRun>",
        encoding="utf-8",
    )


def write_invalid_trx(root, filename="invalid.trx"):
    trx = Path(root) / "TestResults" / filename
    trx.parent.mkdir(parents=True, exist_ok=True)
    trx.write_text("<TestRun><Results>", encoding="utf-8")


def run_main(root):
    output = io.StringIO()
    with mock.patch.object(sys, "argv", ["assert_mongo_test.py", root]), contextlib.redirect_stdout(output):
        code = assert_mongo_test.main()
    return code, output.getvalue()


class AssertMongoTestTests(unittest.TestCase):
    def test_requires_results_directory(self):
        output = io.StringIO()
        with mock.patch.object(sys, "argv", ["assert_mongo_test.py"]), contextlib.redirect_stdout(output):
            code = assert_mongo_test.main()
        self.assertEqual(1, code)
        self.assertIn("Debe indicar el directorio", output.getvalue())

    def test_passed(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Passed")
            code, output = run_main(root)
            self.assertEqual(0, code)
            self.assertIn("PASS", output)

    def test_failed(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Failed")
            self.assertEqual(1, run_main(root)[0])

    def test_skipped(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Skipped")
            self.assertEqual(1, run_main(root)[0])

    def test_not_executed(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "NotExecuted")
            self.assertEqual(1, run_main(root)[0])

    def test_missing(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Passed", test_name="OtherTest")
            self.assertEqual(1, run_main(root)[0])

    def test_missing_results_directory(self):
        with tempfile.TemporaryDirectory() as root:
            self.assertEqual(1, run_main(Path(root) / "missing")[0])

    def test_no_trx(self):
        with tempfile.TemporaryDirectory() as root:
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("No se encontraron TRX", output)

    def test_empty_trx(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("no contienen resultados", output)

    def test_invalid_xml(self):
        with tempfile.TemporaryDirectory() as root:
            write_invalid_trx(root)
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("TRX invalido", output)

    def test_duplicate_passed(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, ["Passed", "Passed"])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("exactamente una", output)

    def test_two_trx_with_same_test(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Passed", filename="first.trx")
            write_trx(root, "Passed", filename="second.trx")
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("2 coincidencias", output)

    def test_valid_and_invalid_trx(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Passed", filename="valid.trx")
            write_invalid_trx(root)
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("TRX invalido", output)

    def test_other_namespace(self):
        with tempfile.TemporaryDirectory() as root:
            name = f"OtherNamespace.{assert_mongo_test.CLASS_AND_METHOD}"
            write_trx(root, "Passed", test_name=name)
            self.assertEqual(1, run_main(root)[0])

    def test_missing_namespace(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Passed", test_name=assert_mongo_test.CLASS_AND_METHOD)
            self.assertEqual(1, run_main(root)[0])

    def test_partial_name(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Passed", test_name=f"{assert_mongo_test.TARGET}Extra")
            self.assertEqual(1, run_main(root)[0])

    def test_unknown_outcome(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Inconclusive")
            self.assertEqual(1, run_main(root)[0])

    def test_error_outcome(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, "Error")
            self.assertEqual(1, run_main(root)[0])


if __name__ == "__main__":
    unittest.main()
