"""Offline fixtures for the product coverage gate."""

from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
import unittest
from xml.etree import ElementTree

import check_coverage as gate
import collect_coverage as coverage


class CoverageGateTests(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        # Exactly 480/800 lines and 360/800 branches. An unweighted
        # average of the projects would be above both floors.
        self.projects = {
            "HelmSharp.Chart": [(231, 500), (157, 500)],
            "HelmSharp.Engine": [(85, 100), (75, 100)],
            "HelmSharp.Release": [(92, 100), (60, 100)],
            "HelmSharp.Kube": [(72, 100), (68, 100)],
            "HelmSharp.Storage": [(0, 0), (0, 0)],
        }
        for name in self.projects:
            folder = self.root / "src" / name
            folder.mkdir(parents=True)
            (folder / f"{name}.csproj").touch()
        self.out = self.root / "artifacts/coverage"
        self.out.mkdir(parents=True)
        self.xml = self.out / coverage.REPORT
        self.table = self.out / "summary.md"

    def write_reports(self):
        report = ElementTree.Element("coverage")
        ElementTree.SubElement(ElementTree.SubElement(report, "sources"), "source").text = "."
        packages = ElementTree.SubElement(report, "packages")
        totals = []
        for index, metric in enumerate(("lines", "branches")):
            covered = sum(v[index][0] for v in self.projects.values())
            valid = sum(v[index][1] for v in self.projects.values())
            report.set(f"{metric}-covered", str(covered))
            report.set(f"{metric}-valid", str(valid))
            totals.append((covered, valid))
        for name, points in self.projects.items():
            package = ElementTree.SubElement(packages, "package", name=name)
            for key, (hits, total) in zip(("line-rate", "branch-rate"), points):
                package.set(key, str(hits / total if total else 1))
        ElementTree.ElementTree(report).write(self.xml)
        rows = ["| Product assembly | Lines | Branches |", "| --- | ---: | ---: |"]
        for name, (lines, branches) in [("All products", totals), *sorted(self.projects.items())]:
            label = f"**{name}**" if name in coverage.CORE or name == "All products" else name
            rows.append(f"| {label} | {coverage.ratio(*lines)} | {coverage.ratio(*branches)} |")
        self.table.write_text("\n".join(rows) + "\n")

    def check(self, code, message):
        with redirect_stderr(StringIO()) as errors, redirect_stdout(StringIO()):
            self.assertEqual(code, gate.main(self.out, self.root), errors.getvalue())
        self.assertIn(message, errors.getvalue())

    def test_exact_floors_pass_including_interface_only_assembly(self):
        self.write_reports()
        self.check(0, "")

    def test_below_aggregate_fails_the_ci_command_even_with_passing_core(self):
        # Run the actual command with its default report path in a tiny checkout.
        scripts = self.root / "scripts"
        scripts.mkdir()
        for module in (gate, coverage):
            source = Path(module.__file__)
            (scripts / source.name).write_bytes(source.read_bytes())
        for index, metric in enumerate(("lines", "branches")):
            with self.subTest(metric=metric):
                counts = self.projects["HelmSharp.Chart"]
                hit, valid = counts[index]
                counts[index] = (hit - 1, valid)
                self.write_reports()
                result = subprocess.run([sys.executable, "-B", "scripts/check_coverage.py"],
                                        cwd=self.root, capture_output=True, text=True)
                self.assertEqual(1, result.returncode, result.stderr)
                self.assertIn(f"All products {metric}", result.stderr)
                counts[index] = (hit, valid)

    def test_each_core_metric_is_independent_of_a_high_aggregate(self):
        self.projects["HelmSharp.Chart"] = [(500, 500), (500, 500)]
        for name in coverage.CORE:
            for index, metric in enumerate(("lines", "branches")):
                with self.subTest(project=name, metric=metric):
                    counts = self.projects[name]
                    hit, valid = counts[index]
                    counts[index] = (hit - 1, valid)
                    self.write_reports()
                    self.check(1, f"{name} {metric}:")
                    counts[index] = (hit, valid)

    def test_a_rounded_up_rate_cannot_hide_a_missing_point(self):
        self.projects["HelmSharp.Engine"][0] = (84999, 100000)
        self.write_reports()
        self.check(1, "HelmSharp.Engine lines: 84999/100000")

    def test_zero_measured_branches_cannot_pass_a_core_gate(self):
        self.projects["HelmSharp.Engine"][1] = (0, 0)
        self.write_reports()
        self.check(1, "HelmSharp.Engine branches: 0/0 (n/a)")

    def test_missing_or_multiple_reports_fail(self):
        for path in (self.xml, self.table):
            with self.subTest(path=path.name):
                self.write_reports()
                path.unlink()
                self.check(2, "Expected only")
                self.write_reports()
                (self.out / "extra").write_bytes(path.read_bytes())
                self.check(2, "Expected only")
                (self.out / "extra").unlink()

    def test_rejects_inconsistent_counts_rates_and_duplicate_or_missing_rows(self):
        for path, old, new in [
            (self.table, "480/800 (60.00%)", "488/800 (61.00%)"),
            (self.table, "231/500 (46.20%)", "232/500 (46.40%)"),
            (self.table, "231/500 (46.20%)", "231/500 (99.00%)"),
            (self.table, "HelmSharp.Engine", "HelmSharp.Kube"),
            (self.xml, 'lines-valid="800"', 'lines-valid="801"'),
            (self.xml, 'branch-rate="0.75"', 'branch-rate="0.95"'),
            (self.xml, "HelmSharp.Kube", "HelmSharp.Engine"),
            (self.xml, "HelmSharp.Storage", "HelmSharp.Unknown"),
        ]:
            with self.subTest(change=new):
                self.write_reports()
                original = path.read_text()
                self.assertIn(old, original)
                path.write_text(original.replace(old, new))
                self.check(2, "Invalid coverage report")
        self.write_reports()
        self.table.write_text("\n".join(self.table.read_text().splitlines()[:-1]))
        self.check(2, "Expected one summary row")

    def test_core_removal_does_not_silently_drop_a_gate(self):
        del self.projects["HelmSharp.Kube"]
        (self.root / "src/HelmSharp.Kube/HelmSharp.Kube.csproj").unlink()
        self.write_reports()
        self.check(2, "Missing a required core project")


if __name__ == "__main__":
    unittest.main()
