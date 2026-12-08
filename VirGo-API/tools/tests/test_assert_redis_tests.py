import contextlib
import importlib.util
import io
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

MODULE_PATH = Path(__file__).resolve().parents[1] / "assert_redis_tests.py"
SPEC = importlib.util.spec_from_file_location("assert_redis_tests", MODULE_PATH)
assert_redis_tests = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(assert_redis_tests)

TARGETS = assert_redis_tests.TARGETS


def write_trx(root, results, filename="result.trx"):
    trx = Path(root) / "TestResults" / filename
    trx.parent.mkdir(parents=True, exist_ok=True)
    rows = "".join(
        f'<UnitTestResult testName="{test_name}" outcome="{outcome}" duration="0:0:0.1000000"/>'
        for test_name, outcome in results
    )
    trx.write_text(
        '<?xml version="1.0" encoding="utf-8"?>'
        '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
        f"<Results>{rows}</Results></TestRun>",
        encoding="utf-8",
    )


def write_invalid_trx(root, filename="invalid.trx"):
    trx = Path(root) / "TestResults" / filename
    trx.parent.mkdir(parents=True, exist_ok=True)
    trx.write_text("<TestRun><Results>", encoding="utf-8")


def run_main(root):
    output = io.StringIO()
    with mock.patch.object(sys, "argv", ["assert_redis_tests.py", root]), contextlib.redirect_stdout(output):
        code = assert_redis_tests.main()
    return code, output.getvalue()


class AssertRedisTestsTests(unittest.TestCase):
    def test_requires_results_directory(self):
        output = io.StringIO()
        with mock.patch.object(sys, "argv", ["assert_redis_tests.py"]), contextlib.redirect_stdout(output):
            code = assert_redis_tests.main()
        self.assertEqual(1, code)
        self.assertIn("Debe indicar el directorio", output.getvalue())

    def test_all_passed(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(target, "Passed") for target in TARGETS])
            code, output = run_main(root)
            self.assertEqual(0, code)
            self.assertIn("RedisCacheTests: 3/3 PASS", output)

    def test_all_passed_across_multiple_trx_files(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(TARGETS[0], "Passed")], filename="first.trx")
            write_trx(root, [(TARGETS[1], "Passed"), (TARGETS[2], "Passed")], filename="second.trx")
            code, output = run_main(root)
            self.assertEqual(0, code)
            self.assertIn("RedisCacheTests: 3/3 PASS", output)

    def test_missing_one(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(TARGETS[0], "Passed"), (TARGETS[1], "Passed")])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn(TARGETS[2], output)

    def test_missing_all(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [("VirGo.IntegrationTests.OtherTests.SomethingElse", "Passed")])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("No se encontro", output)

    def test_duplicate_in_one_trx(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(TARGETS[0], "Passed"), (TARGETS[0], "Passed"), (TARGETS[1], "Passed"), (TARGETS[2], "Passed")])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("2 coincidencias", output)

    def test_duplicate_across_trx_files(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(TARGETS[0], "Passed"), (TARGETS[1], "Passed"), (TARGETS[2], "Passed")], filename="first.trx")
            write_trx(root, [(TARGETS[0], "Passed")], filename="second.trx")
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("2 coincidencias", output)

    def test_skipped(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(TARGETS[0], "Skipped"), (TARGETS[1], "Passed"), (TARGETS[2], "Passed")])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("no tiene outcome Passed", output)

    def test_failed(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(TARGETS[0], "Passed"), (TARGETS[1], "Failed"), (TARGETS[2], "Passed")])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("no tiene outcome Passed", output)

    def test_not_executed(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(TARGETS[0], "Passed"), (TARGETS[1], "Passed"), (TARGETS[2], "NotExecuted")])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("no tiene outcome Passed", output)

    def test_unknown_outcome(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(TARGETS[0], "Passed"), (TARGETS[1], "Passed"), (TARGETS[2], "Inconclusive")])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("no tiene outcome Passed", output)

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

    def test_valid_and_invalid_trx(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(target, "Passed") for target in TARGETS], filename="valid.trx")
            write_invalid_trx(root)
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("TRX invalido", output)

    def test_partial_name_does_not_match(self):
        with tempfile.TemporaryDirectory() as root:
            write_trx(root, [(f"{target}Extra", "Passed") for target in TARGETS])
            code, output = run_main(root)
            self.assertEqual(1, code)
            self.assertIn("No se encontro", output)


if __name__ == "__main__":
    unittest.main()
