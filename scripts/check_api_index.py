"""Compare both checked-in Public API indexes with fresh Roslyn output, without editing docs."""

from itertools import zip_longest
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory


EN = Path("docs/api/generated")
ZH = Path("docs/zh/api/generated")


def pages(directory):
    if directory.is_symlink():
        raise ValueError(f"Expected a regular directory: {directory}")
    if not directory.exists():
        return {}
    result = {}
    for path in directory.iterdir():
        if path.is_symlink() or not path.is_file():
            raise ValueError(f"Unexpected entry in generated index: {path}")
        if path.suffix.lower() == ".md":
            result[path.name] = path.read_bytes()
    return result


def differences(root, generated):
    expected = {folder: pages(generated / folder) for folder in (EN, ZH)}
    if not expected[EN] or expected[EN].keys() != expected[ZH].keys():
        raise ValueError("Generator did not produce matching, nonempty English and Chinese page sets.")

    changes = []
    for folder, new in expected.items():
        old = pages(root / folder)
        for name in sorted(old.keys() | new.keys()):
            path = (folder / name).as_posix()
            if name not in old:
                changes.append(f"Missing: {path}")
            elif name not in new:
                changes.append(f"Obsolete: {path}")
            elif old[name] != new[name]:
                lines = zip_longest(old[name].splitlines(keepends=True), new[name].splitlines(keepends=True))
                first = next(i for i, (a, b) in enumerate(lines, 1) if a != b)
                changes.append(f"Changed: {path}:{first}")
    return changes


def main(root=Path(__file__).resolve().parents[1]):
    try:
        with TemporaryDirectory(prefix="helmsharp-index-") as temp:
            output = Path(temp)
            subprocess.run([
                "dotnet", "run", "--project", "tools/HelmSharp.ApiIndex",
                "--configuration", "Release", "--no-restore", "--",
                "--repo-root", str(root), "--output-en", str(output / EN), "--output-zh", str(output / ZH),
            ], cwd=root, check=True)
            changes = differences(root, output)
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        print(f"Could not verify the Public API index: {error}", file=sys.stderr)
        return 2
    if changes:
        print(*changes, sep="\n", file=sys.stderr)
        print("Run pwsh docs/scripts/generate-api-reference.ps1 and commit both generated directories.",
              file=sys.stderr)
        return 1
    print("Both Public API indexes are up to date.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
