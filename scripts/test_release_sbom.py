"""Disposable packages and restore evidence; requires only the pinned local schema."""

from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
from zipfile import ZipFile

import release_sbom as sbom


SCHEMA = Path(__file__).resolve().parents[1] / "artifacts" / "bom-1.6.schema.json"
RELEASE = "2.2.0-preview.1"
TARGETS = {"net8.0": "1.5.0", "net10.0": "1.6.0"}
ROOT = "HelmSharp.App"
BASE = "HelmSharp.Core"
MARKER = "local-placeholder-not-for-inventory"


class ReleaseFixture(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.validator = sbom.validator(SCHEMA)

    def setUp(self):
        folder = TemporaryDirectory(prefix=MARKER)
        self.addCleanup(folder.cleanup)
        self.work = Path(folder.name)
        self.src = self.work / "src"
        self.packages = self.work / "packages"
        self.packages.mkdir()
        self.output = self.work / "sbom"
        for name in (ROOT, BASE):
            project = self.src / name
            (project / "obj").mkdir(parents=True)
            (project / f"{name}.csproj").write_text("<Project />")
            self.write_assets(name)
            self.write_package(name)

    def write_assets(self, name, mutate=None):
        data = {
            "project": {"version": "2.1.0", "restore": {"projectName": name, "projectPath": MARKER},
                        "frameworks": {}},
            "targets": {}, "libraries": {}, "projectFileDependencyGroups": {},
        }
        for tf, leaf in TARGETS.items():
            deps = {"BuildOnly": {"suppressParent": "All", "version": "[3.0.0, )"}}
            target = {"BuildOnly/3.0.0": {"type": "package"}}
            direct = ["BuildOnly >= 3.0.0"]
            if name == ROOT:
                deps["External"] = {"version": "[1.0.0, )"}
                direct += ["External >= 1.0.0", f"{BASE} >= 2.1.0"]
                target[f"{BASE}/2.1.0"] = {"type": "project"}
                target["External/1.0.0"] = {"type": "package", "dependencies": {"Leaf": leaf}}
                target[f"Leaf/{leaf}"] = {"type": "package"}
            data["targets"][tf] = target
            data["projectFileDependencyGroups"][tf] = direct
            data["project"]["frameworks"][tf] = {"dependencies": deps}
            for identity, entry in target.items():
                data["libraries"][identity] = {"type": entry["type"], "path": MARKER}
        if mutate:
            mutate(data)
        (self.src / name / "obj/project.assets.json").write_text(json.dumps(data))

    def write_package(self, name, replace=None):
        deps = (f'<dependency id="{BASE}" version="{RELEASE}" />'
                '<dependency id="External" version="1.0.0" />') if name == ROOT else ""
        groups = "".join(f'<group targetFramework="{tf}">{deps}</group>' for tf in TARGETS)
        xml = (f'<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">'
               f'<metadata><id>{name}</id><version>{RELEASE}</version><authors>{MARKER}</authors>'
               f'<dependencies>{groups}</dependencies></metadata></package>')
        if replace:
            xml = xml.replace(*replace, 1)
        with ZipFile(self.packages / f"{name}.{RELEASE}.nupkg", "w") as package:
            package.writestr(f"{name}.nuspec", xml)
            for tf in TARGETS:
                package.writestr(f"lib/{tf}/{name}.dll", b"fixture")

    def run_cli(self, *options, success=True):
        messages = StringIO()
        with redirect_stdout(messages), redirect_stderr(messages):
            status = sbom.main(["--src", str(self.src), "--packages", str(self.packages),
                                "--schema", str(SCHEMA), "--version", RELEASE,
                                "--output", str(self.output), *options])
        self.assertNotIn(MARKER, messages.getvalue())
        self.assertEqual(0 if success else 1, status, messages.getvalue())


class ReleaseInventoryTests(ReleaseFixture):
    def test_schema_exact_graph_per_target_including_leaves_and_release_override(self):
        self.run_cli()
        self.assertEqual(4, len(list(self.output.iterdir())))
        for tf, leaf in TARGETS.items():
            payload = (self.output / f"{ROOT}.{RELEASE}.{tf}.cdx.json").read_text()
            self.assertNotIn(MARKER, payload)
            self.assertNotIn("BuildOnly", payload)
            bom = json.loads(payload)
            self.validator.validate(bom)
            root = f"pkg:nuget/{ROOT}@{RELEASE}"
            base = f"pkg:nuget/{BASE}@{RELEASE}"
            external = "pkg:nuget/External@1.0.0"
            transitive = f"pkg:nuget/Leaf@{leaf}"
            self.assertEqual(root, bom["metadata"]["component"]["purl"])
            self.assertEqual(tf, bom["metadata"]["properties"][0]["value"])
            self.assertCountEqual([base, external, transitive], [c["purl"] for c in bom["components"]])
            self.assertEqual({root: [external, base], base: [], external: [transitive], transitive: []},
                             {e["ref"]: e["dependsOn"] for e in bom["dependencies"]})
            empty = json.loads((self.output / f"{BASE}.{RELEASE}.{tf}.cdx.json").read_bytes())
            self.assertEqual([], empty["components"])
            self.assertEqual([{"ref": base, "dependsOn": []}], empty["dependencies"])

    def test_order_and_non_graph_metadata_do_not_affect_bytes(self):
        self.run_cli()

        def reorder(data):
            data["targets"] = dict(reversed(data["targets"].items()))
            data["project"]["restore"]["projectPath"] = "different"
            for group in data["projectFileDependencyGroups"].values():
                group.reverse()

        self.write_assets(ROOT, reorder)
        self.write_package(ROOT, (MARKER, "different"))
        self.run_cli("--check")
        self.run_cli(success=False)  # Existing output is never overwritten.

    def test_check_detects_changes_even_when_schema_still_accepts_them(self):
        self.run_cli()
        path = next(self.output.iterdir())
        bom = json.loads(path.read_bytes())
        bom["metadata"]["component"]["version"] = "2.2.1"
        self.validator.validate(bom)
        path.write_text(json.dumps(bom))
        self.run_cli("--check", success=False)
        path.unlink()
        self.run_cli("--check", success=False)

    def test_unexpected_or_missing_package(self):
        extra = self.packages / "extra.nupkg"
        extra.write_bytes(b"")
        self.run_cli(success=False)
        extra.unlink()
        (self.packages / f"{BASE}.{RELEASE}.nupkg").unlink()
        self.run_cli(success=False)
        self.assertFalse(self.output.exists())

    def test_corrupt_archive_and_missing_restore_evidence(self):
        (self.packages / f"{ROOT}.{RELEASE}.nupkg").write_bytes(b"not a package")
        self.run_cli(success=False)
        self.write_package(ROOT)
        (self.src / BASE / "obj/project.assets.json").unlink()
        self.run_cli(success=False)
        self.assertFalse(self.output.exists())

    def test_reachable_dependency_is_included_even_if_also_used_privately(self):
        self.run_cli()

        def share(data):
            for tf, target in data["targets"].items():
                target["BuildOnly/3.0.0"]["dependencies"] = {"Leaf": TARGETS[tf]}

        self.write_assets(ROOT, share)
        self.run_cli("--check")

    def test_bad_package_metadata_or_graph_fails_before_output(self):
        for change in [(ROOT, "Other"), (RELEASE, "1.0.0"), ("net8.0", "net10.0"),
                       ('version="1.0.0"', 'version="2.0.0"'),
                       (f'version="{RELEASE}"', 'version="2.1.0"'),
                       (f'id="{BASE}"', 'id="External"'),
                       (f'<dependency id="{BASE}" version="{RELEASE}" />', "")]:
            with self.subTest(change=change):
                self.write_package(ROOT, change)
                self.run_cli(success=False)
                self.assertFalse(self.output.exists())

    def test_missing_target_stale_versions_and_disconnected_edges(self):
        for change in [
            lambda data: data["targets"].pop("net10.0"),
            lambda data: data["targets"]["net8.0"].update({"leaf/1.5.1": {"type": "package"}}),
            lambda data: data["project"]["frameworks"]["net8.0"]["dependencies"]["External"]
                .update(version="[1.0.0, 2.0.0)"),
            lambda data: data["targets"]["net8.0"].pop("Leaf/1.5.0"),
            lambda data: data["targets"]["net8.0"]["External/1.0.0"].pop("dependencies"),
            lambda data: data["targets"]["net8.0"]["External/1.0.0"]["dependencies"].update(Leaf="9.0.0"),
            lambda data: data["targets"]["net8.0"]["External/1.0.0"]["dependencies"].update(External="1.0.0"),
            lambda data: data["project"]["restore"].update(projectName=MARKER),
        ]:
            with self.subTest(change=change):
                self.write_assets(ROOT, change)
                self.run_cli(success=False)
                self.assertFalse(self.output.exists())

    def test_schema_digest_and_standard_validation_are_both_required(self):
        wrong = self.work / "schema.json"
        wrong.write_text("{}")
        self.run_cli("--schema", str(wrong), success=False)
        with patch.object(sbom, "document", return_value={"bomFormat": "not-CycloneDX"}):
            self.run_cli(success=False)
        self.assertFalse(self.output.exists())


if __name__ == "__main__":
    unittest.main()
