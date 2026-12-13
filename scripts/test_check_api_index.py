"""Exercise the freshness check with isolated, bilingual output directories."""

from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import check_api_index as index


class FreshnessTests(unittest.TestCase):
    def setUp(self):
        temp = TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        for folder in (index.EN, index.ZH):
            (self.root / folder).mkdir(parents=True)
            (self.root / folder / "sample.md").write_bytes(b"Public API index\nSource: Example.cs#L7\n")

    def generate(self, command, *, cwd, check):
        self.assertEqual(self.root, cwd)
        self.assertTrue(check)
        self.assertIn("tools/HelmSharp.ApiIndex", command)
        for flag in ("--output-en", "--output-zh"):
            output = Path(command[command.index(flag) + 1])
            self.assertNotIn(self.root, output.parents)
            output.mkdir(parents=True)
            (output / "sample.md").write_bytes(b"Public API index\nSource: Example.cs#L7\n")

    def run_check(self, expected, generate):
        messages = StringIO()
        with patch.object(subprocess, "run", side_effect=generate), redirect_stderr(messages), redirect_stdout(messages):
            self.assertEqual(expected, index.main(self.root), messages.getvalue())
        return messages.getvalue()

    def test_current_pages_match_and_unrelated_edits_are_ignored(self):
        (self.root / "README.md").write_bytes(b"other changes")
        self.run_check(0, self.generate)

    def test_reports_line_number_drift_missing_and_obsolete_pages_without_rewriting(self):
        changed = self.root / index.ZH / "sample.md"
        changed.write_bytes(b"Public API index\nSource: Example.cs#L6\n")
        (self.root / index.EN / "sample.md").rename(self.root / index.EN / "old.md")
        messages = self.run_check(1, self.generate)
        self.assertIn("Changed: docs/zh/api/generated/sample.md:2", messages)
        self.assertIn("Missing: docs/api/generated/sample.md", messages)
        self.assertIn("Obsolete: docs/api/generated/old.md", messages)
        self.assertIn("pwsh docs/scripts/generate-api-reference.ps1", messages)
        self.assertIn(b"#L6", changed.read_bytes())
        self.assertTrue((self.root / index.EN / "old.md").exists())
        self.assertFalse((self.root / index.EN / "sample.md").exists())

    def test_empty_asymmetric_and_failed_generation_cannot_pass(self):
        def one_language(command, **kwargs):
            self.generate(command, **kwargs)
            (Path(command[command.index("--output-zh") + 1]) / "sample.md").unlink()

        self.run_check(2, lambda *args, **kwargs: None)
        self.run_check(2, one_language)
        self.run_check(2, subprocess.CalledProcessError(1, "dotnet"))


if __name__ == "__main__":
    unittest.main()
