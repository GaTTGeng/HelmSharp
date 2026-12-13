"""Small Coverlet fixtures for the serial product coverage command."""

import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from xml.etree import ElementTree

import collect_coverage as coverage


class CoverageTests(unittest.TestCase):
    def setUp(self):
        folder = TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        for name in ["HelmSharp.Engine", "HelmSharp.Chart", "HelmSharp.Storage"]:
            project = self.root / "src" / name
            project.mkdir(parents=True)
            (project / f"{name}.csproj").touch()
            (project / "Example.cs").touch()
        self.report = self.root / coverage.REPORT
        self.xml = """<coverage lines-covered="2" lines-valid="3" branches-covered="1" branches-valid="2">
          <sources><source>/local-checkout/src/</source></sources>
          <packages>
            <package name="HelmSharp.Engine"><classes>
              <class filename="/local-checkout/src/HelmSharp.Engine/Example.cs">
                <methods><method><lines><line hits="1" /></lines></method></methods>
                <lines><line hits="1" /><line hits="0" /></lines>
              </class>
            </classes></package>
            <package name="HelmSharp.Chart"><classes>
              <class filename="C:\\local-checkout\\src\\HelmSharp.Chart\\Example.cs">
                <lines><line hits="20" /></lines>
              </class>
            </classes></package>
            <package name="HelmSharp.Storage"><classes /></package>
          </packages>
        </coverage>"""
        self.report.write_text(self.xml)
        self.details = self.root / "coverage.json"
        engine = {
            "Lines": {"10": 1, "20": 0},
            "Branches": [
                {"Line": 11, "Hits": 1, "IsReachable": True},
                {"Line": 11, "Hits": 0, "IsReachable": True},
                {"Line": 11, "Hits": 0, "IsReachable": False},
            ],
        }
        chart = {"Lines": {"1": 20}, "Branches": []}
        self.details.write_text(json.dumps({
            "HelmSharp.Engine.dll": {"Example.cs": {"A": {"Run": engine}}},
            "HelmSharp.Chart.dll": {"Example.cs": {"B": {"Run": chart}}},
            "HelmSharp.Storage.dll": {},
        }))

    def test_counts_include_reachable_branches_without_a_matching_line(self):
        tree, table = coverage.summary(self.root, self.root)
        self.assertIn("**All products** | 2/3 (66.66%) | 1/2 (50.00%)", table)
        self.assertIn("**HelmSharp.Engine** | 1/2 (50.00%) | 1/2 (50.00%)", table)
        self.assertIn("HelmSharp.Chart | 1/1 (100.00%) | 0/0 (n/a)", table)
        self.assertIn("HelmSharp.Storage | 0/0 (n/a) | 0/0 (n/a)", table)
        raw = ElementTree.tostring(tree.getroot(), encoding="unicode")
        self.assertNotIn("local-checkout", raw)
        self.assertIn("src/HelmSharp.Engine/Example.cs", raw)
        self.assertIn("src/HelmSharp.Chart/Example.cs", raw)

    def test_missing_mixed_or_duplicate_reports_fail(self):
        other = self.root / "results"
        other.mkdir()
        self.report.rename(other / coverage.REPORT)
        with self.assertRaises(ValueError):
            coverage.summary(other, self.root)
        with self.assertRaises(ValueError):
            coverage.summary(self.root, self.root)
        self.report.write_text(self.xml)
        with self.assertRaises(ValueError):
            coverage.summary(self.root, self.root)

    def test_missing_duplicate_foreign_or_inconsistent_data_fails(self):
        for before, after in [
            ("HelmSharp.Chart", "HelmSharp.Engine"),
            ("HelmSharp.Chart", "HelmSharp.Tests"),
            ("Example.cs", "Example.g.cs"),
            ("Example.cs", "Missing.cs"),
            ("Example.cs", "../Example.cs"),
            ('branches-valid="2"', 'branches-valid="3"'),
            ('lines-valid="3"', 'lines-valid="4"'),
        ]:
            with self.subTest(after=after):
                self.report.write_text(self.xml.replace(before, after))
                with self.assertRaises(ValueError):
                    coverage.summary(self.root, self.root)
        (self.root / "src/HelmSharp.Chart/Extra.csproj").touch()
        self.report.write_text(self.xml)
        with self.assertRaisesRegex(ValueError, "Missing"):
            coverage.summary(self.root, self.root)

    def test_report_command_uses_fresh_results_and_never_exports_json(self):
        def run(args, *, check, cwd, env):
            self.assertTrue(check)
            self.assertNotIn("--no-build", args)
            self.assertEqual(self.root, cwd)
            self.assertIn("Category!=Kind", args)
            self.assertIn("-m:1", args)
            self.assertEqual("net10.0", args[args.index("-f") + 1])
            self.assertEqual("0", env["HELM_SHARP_KIND_TESTS"])
            reports = Path(args[args.index("--results-directory") + 1])
            reports.mkdir()
            (reports / coverage.REPORT).write_text(self.xml)
            (reports / "coverage.json").write_bytes(self.details.read_bytes())

        with (patch.object(coverage, "ROOT", self.root),
              patch("subprocess.check_output", return_value="v4.2.2+test"),
              patch("subprocess.run", side_effect=run),
              patch("builtins.print")):
            self.assertEqual(0, coverage.main())
        output = self.root / "artifacts/coverage"
        self.assertEqual({coverage.REPORT, "summary.md"}, {p.name for p in output.iterdir()})
        self.assertNotIn("local-checkout", (output / coverage.REPORT).read_text())

    def test_unexpected_xml_payloads_are_not_report_metadata(self):
        for before, after in [
            ('<method>', '<method signature="(/local/private/file)">'),
            ('<method>', '<method name="C:\\local\\file">'),
            ('<line hits="1"', '<line note="fixture-value" hits="1"'),
            ('</lines>', 'fixture-value</lines>'),
            ('</coverage>', '<output>fixture-value</output></coverage>'),
            ('</coverage>', '<sources><source>/local/private</source></sources></coverage>'),
        ]:
            with self.subTest(after=after):
                self.report.write_text(self.xml.replace(before, after))
                with self.assertRaises(ValueError):
                    coverage.summary(self.root, self.root)

    def test_ci_reuses_existing_build_and_requires_fresh_output(self):
        def run(args, *, check, cwd, env):
            self.assertIn("--no-build", args)
            self.assertIn("-p:TestTfmsInParallel=false", args)
            self.assertEqual("net10.0", args[args.index("-f") + 1])
            reports = Path(args[args.index("--results-directory") + 1])
            reports.mkdir()
            (reports / coverage.REPORT).write_text(self.xml)
            (reports / "coverage.json").write_bytes(self.details.read_bytes())
            (reports / "tests.trx").write_text("fixture-value")

        with (patch.object(coverage, "ROOT", self.root),
              patch("subprocess.check_output", return_value="v4.2.2+test"),
              patch("subprocess.run", side_effect=run),
              patch("builtins.print")):
            self.assertEqual(0, coverage.main(ci=True))
            output = self.root / "artifacts/coverage"
            self.assertEqual({coverage.REPORT, "summary.md"}, {p.name for p in output.iterdir()})
            for path in output.iterdir():
                self.assertTrue(path.is_file() and not path.is_symlink())
                self.assertNotIn("local-checkout", path.read_text())
                self.assertNotIn("fixture-value", path.read_text())
            (output / "summary.md").write_text("previous")
            self.assertEqual(1, coverage.main(ci=True))
            self.assertEqual("previous", (output / "summary.md").read_text())

    def test_ci_rejects_redirected_report_roots_and_source_files(self):
        other = self.root / "other"
        other.mkdir()
        try:
            (self.root / "artifacts").symlink_to(other, target_is_directory=True)
        except OSError as error:
            self.skipTest(f"Cannot create fixture symlinks: {error}")
        pair = coverage.summary(self.root, self.root)
        with (patch.object(coverage, "ROOT", self.root),
              patch.object(coverage, "collect", return_value=pair), patch("builtins.print")):
            self.assertEqual(1, coverage.main(ci=True))
        self.assertFalse((other / "coverage").exists())
        link = self.root / "src/HelmSharp.Chart/Linked.cs"
        link.symlink_to(self.root / "src/HelmSharp.Chart/Example.cs")
        self.report.write_text(self.xml.replace("HelmSharp.Chart\\Example.cs", "HelmSharp.Chart\\Linked.cs"))
        with self.assertRaises(ValueError):
            coverage.summary(self.root, self.root)

    def test_wrong_helm_version_cannot_silently_reduce_golden_coverage(self):
        with patch("subprocess.check_output", return_value="v3.0.0"), patch("subprocess.run") as run:
            with self.assertRaisesRegex(ValueError, "Helm v4.2.2"):
                coverage.collect(self.root)
            run.assert_not_called()


if __name__ == "__main__":
    unittest.main()
