"""Exercise the release check with a disposable local Git remote and checkout."""

import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

GUARD = Path(__file__).with_name("verify_maintenance_release.py").resolve()


class MaintenanceReleaseTests(unittest.TestCase):
    def setUp(self):
        root = tempfile.TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.repo = Path(root.name) / "source"
        self.repo.mkdir()
        self.git("init", "-q", "-b", "maintenance/2.x")
        self.git("config", "user.name", "Fixture")
        self.git("config", "user.email", "fixture@example.invalid")
        self.git("config", "commit.gpgsign", "false")
        self.git("config", "tag.gpgsign", "false")
        props = self.repo / "src" / "Directory.Build.props"
        props.parent.mkdir()
        props.write_text("<Project><PropertyGroup><Version>2.3.0</Version></PropertyGroup></Project>")
        self.git("add", "src")
        self.git("commit", "-qm", "Set maintenance version")
        self.git("tag", "-a", "2.3.0", "-m", "Fixture release")
        subprocess.run(["git", "clone", "-q", str(self.repo), str(Path(root.name) / "checkout")], check=True)
        self.checkout = Path(root.name) / "checkout"
        self.output = Path(root.name) / "env"
        self.env = dict(os.environ, GITHUB_REPOSITORY="GaTTGeng/HelmSharp", GITHUB_EVENT_NAME="push",
                        GITHUB_REF_NAME="2.3.0", GITHUB_REF_TYPE="tag", GITHUB_REF="refs/tags/2.3.0",
                        GITHUB_REF_PROTECTED="true", GITHUB_SHA=self.git("rev-parse", "HEAD"),
                        GITHUB_ENV=str(self.output))

    def git(self, *args):
        return subprocess.check_output(["git", *args], cwd=self.repo, text=True).strip()

    def check_guard(self, **changes):
        return subprocess.run([sys.executable, str(GUARD)], cwd=self.checkout,
                              env=self.env | changes, capture_output=True, text=True)

    def test_current_tip(self):
        result = self.check_guard()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(self.output.read_text().splitlines(), ["PACKAGE_VERSION=2.3.0", "ASSEMBLY_FILE_VERSION=2.3.0.0"])

    def test_context_and_version(self):
        for change in ({"GITHUB_EVENT_NAME": "workflow_dispatch"}, {"GITHUB_REPOSITORY": "fixture/HelmSharp"},
                       {"GITHUB_REF_PROTECTED": "false"}, {"GITHUB_REF_TYPE": "branch"},
                       {"GITHUB_SHA": "0" * 40}):
            with self.subTest(change=change):
                self.assertNotEqual(self.check_guard(**change).returncode, 0)
        for tag in ("3.0.0", "v2.3.0", "2.3.0-preview.1", "2.3.0+1", "2.03.0"):
            with self.subTest(tag=tag):
                self.assertNotEqual(self.check_guard(GITHUB_REF_NAME=tag, GITHUB_REF="refs/tags/" + tag).returncode, 0)
        self.assertFalse(self.output.exists())

    def test_different_declared_version(self):
        (self.checkout / "src" / "Directory.Build.props").write_text("<Project><PropertyGroup><Version>2.2.0</Version></PropertyGroup></Project>")
        self.assertIn("must match Version", self.check_guard().stderr)
        self.assertFalse(self.output.exists())

    def test_previous_tip(self):
        self.git("commit", "--allow-empty", "-qm", "Advance maintenance tip")
        self.assertIn("current maintenance/2.x tip", self.check_guard().stderr)
        self.assertFalse(self.output.exists())


if __name__ == "__main__":
    unittest.main()
