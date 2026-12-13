"""Run against generated package, symbol and inventory fixtures only."""

from contextlib import redirect_stderr, redirect_stdout
import hashlib
from io import StringIO
import shutil
import unittest
from unittest.mock import patch
from zipfile import ZipFile

import release_checksums as checksums
import release_sbom as sbom
from test_release_sbom import BASE, MARKER, RELEASE, ROOT, SCHEMA, TARGETS, ReleaseFixture


class ReleaseChecksumTests(ReleaseFixture):
    def setUp(self):
        super().setUp()
        self.run_cli()
        self.sums = self.work / "SHA256SUMS"
        for name in (ROOT, BASE):
            self.write_symbols(name)

    def write_symbols(self, name, replace=None, targets=TARGETS, content=b"BSJBfixture"):
        with ZipFile(self.packages / f"{name}.{RELEASE}.nupkg") as binary:
            manifest = binary.read(f"{name}.nuspec").decode()
        types = '<packageTypes><packageType name="SymbolsPackage" /></packageTypes>'
        manifest = manifest.replace("<metadata>", "<metadata>" + types)
        if replace:
            manifest = manifest.replace(*replace, 1)
        with ZipFile(self.packages / f"{name}.{RELEASE}.snupkg", "w") as archive:
            archive.writestr(f"{name}.nuspec", manifest)
            for tf in targets:
                archive.writestr(f"lib/{tf}/{name}.pdb", content)

    def run_checksums(self, *args, success=True, root=None):
        messages = StringIO()
        with redirect_stdout(messages), redirect_stderr(messages):
            status = checksums.main(["--src", str(self.src), "--artifacts", str(root or self.work),
                                     "--schema", str(SCHEMA), "--version", RELEASE, *args])
        self.assertNotIn(MARKER, messages.getvalue())
        self.assertEqual(0 if success else 1, status, messages.getvalue())

    def test_gnu_binary_manifest_is_complete_sorted_and_location_independent(self):
        self.run_checksums()
        data = self.sums.read_bytes()
        files = sorted([*self.packages.iterdir(), *self.output.iterdir()])
        expected = [f"{hashlib.sha256(f.read_bytes()).hexdigest()} *{f.parent.name}/{f.name}" for f in files]
        self.assertEqual(8, len(expected))
        self.assertEqual(("\n".join(expected) + "\n").encode("ascii"), data)
        self.assertNotIn(MARKER.encode(), data)
        other = self.work / "relocated"
        shutil.copytree(self.output, other / "sbom")
        shutil.copytree(self.packages, other / "packages")
        self.run_checksums(root=other)
        self.assertEqual(data, (other / "SHA256SUMS").read_bytes())
        self.run_checksums("--check")
        self.run_checksums(success=False)
        self.assertEqual(data, self.sums.read_bytes())

    def test_missing_extra_or_duplicate_artifacts_fail_before_output(self):
        for path in [next(self.packages.glob("*.nupkg")), next(self.packages.glob("*.snupkg")),
                     next(self.output.glob("*.cdx.json"))]:
            with self.subTest(kind=path.suffix):
                held = path.rename(self.work / "held")
                self.run_checksums(success=False)
                held.rename(path)
                duplicate = path.with_name("Copy." + path.name)
                shutil.copyfile(path, duplicate)
                self.run_checksums(success=False)
                duplicate.unlink()
        (self.packages / "extra.txt").write_bytes(b"unexpected")
        self.run_checksums(success=False)
        self.assertFalse(self.sums.exists())

    def test_linked_artifact_is_not_an_independent_release_file(self):
        entry = next(self.output.iterdir())
        original = entry.rename(self.work / "original")
        try:
            entry.symlink_to(original)
        except OSError:
            self.skipTest("File links unavailable")
        self.run_checksums(success=False)
        self.assertFalse(self.sums.exists())

    def test_symbol_manifest_targets_and_payload_must_match(self):
        for change in [
            {"replace": (f"<id>{ROOT}", f"<id>{BASE}")},
            {"replace": (RELEASE, "9.0.0")},
            {"replace": ("SymbolsPackage", "Other")},
            {"replace": ('version="1.0.0"', 'version="9.0.0"')},
            {"targets": ["net8.0"]},
            {"content": b"not debug metadata"},
        ]:
            with self.subTest(change=change):
                self.write_symbols(ROOT, **change)
                self.run_checksums(success=False)
                self.assertFalse(self.sums.exists())

    def test_duplicate_archive_entry_or_damaged_binary_is_rejected(self):
        path = self.packages / f"{ROOT}.{RELEASE}.nupkg"
        with ZipFile(path, "a") as archive:
            archive.writestr(f"LIB/NET8.0/{ROOT}.DLL", b"extra")
        self.run_checksums(success=False)
        self.write_package(ROOT)
        path.write_bytes(path.read_bytes().replace(b"fixture", b"damaged"))
        self.run_checksums(success=False)
        self.assertFalse(self.sums.exists())

    def test_valid_zip_metadata_change_after_generation_breaks_verification(self):
        self.run_checksums()
        before = self.sums.read_bytes()
        for extension in ("nupkg", "snupkg"):
            path = self.packages / f"{ROOT}.{RELEASE}.{extension}"
            previous = path.read_bytes()
            with ZipFile(path, "a") as archive:
                archive.comment = b"changed"
            self.run_checksums("--check", success=False)
            path.write_bytes(previous)
        self.assertEqual(before, self.sums.read_bytes())

    def test_inventory_drift_is_rejected_before_output(self):
        doc = next(self.output.iterdir())
        doc.write_bytes(doc.read_bytes() + b" ")
        self.run_checksums(success=False)
        self.assertFalse(self.sums.exists())

    def test_verification_rejects_incomplete_duplicate_or_noncanonical_lines(self):
        self.run_checksums("--check", success=False)
        self.run_checksums()
        lines = self.sums.read_bytes().splitlines(keepends=True)
        for changed in [lines[:-1], lines + lines[:1], list(reversed(lines)), [b"unrecognized\n"]]:
            self.sums.write_bytes(b"".join(changed))
            self.run_checksums("--check", success=False)
            self.assertEqual(b"".join(changed), self.sums.read_bytes())

    def test_mid_validation_change_prevents_manifest_creation(self):
        inventory = sbom.inventory

        def change_input(*args, **kwargs):
            expected = inventory(*args, **kwargs)
            with ZipFile(next(self.packages.glob("*.snupkg")), "a") as archive:
                archive.comment = b"concurrent change"
            return expected

        with patch.object(sbom, "inventory", side_effect=change_input):
            self.run_checksums(success=False)
        self.assertFalse(self.sums.exists())


if __name__ == "__main__":
    unittest.main()
