"""Collect one serialized product coverage run and write a path-normalized report."""

import argparse
from collections import Counter
import json
import os
from pathlib import Path
import re
import subprocess
import sys
from tempfile import TemporaryDirectory
from xml.etree import ElementTree


ROOT = Path(__file__).resolve().parents[1]
REPORT = "coverage.cobertura.xml"
CORE = {"HelmSharp.Engine", "HelmSharp.Kube", "HelmSharp.Release"}


# Coverlet's Cobertura vocabulary only. Do not forward arbitrary payloads or
# extra source lists from the original XML into the downloadable report.
RATES = {"line-rate", "branch-rate", "complexity"}
SHAPE = {
    "coverage": ({"sources", "packages"}, RATES | {"version", "timestamp", "lines-covered",
                                                  "lines-valid", "branches-covered", "branches-valid"}),
    "sources": ({"source"}, set()),
    "source": (set(), set()),
    "packages": ({"package"}, set()),
    "package": ({"classes"}, RATES | {"name"}),
    "classes": ({"class"}, set()),
    "class": ({"methods", "lines"}, RATES | {"name", "filename"}),
    "methods": ({"method"}, set()),
    "method": ({"lines"}, RATES | {"name", "signature"}),
    "lines": ({"line"}, set()),
    "line": ({"conditions"}, {"number", "hits", "branch", "condition-coverage"}),
    "conditions": ({"condition"}, set()),
    "condition": (set(), {"number", "type", "coverage"}),
}
VALUES = {
    "name": r"[\w.+<>|$/`]+",
    "signature": r"\([\w.+<>|$/`,\[\]&*]*\)",
    "branch": r"True|False",
    "type": r"jump|switch",
    "coverage": r"[0-9.]+%",
    "condition-coverage": r"[0-9.]+% \([0-9]+/[0-9]+\)",
}


def check_report(coverage):
    if len(coverage.findall("sources")) != 1:
        raise ValueError("Expected a single normalized source list.")
    for node in coverage.iter():
        children, attributes = SHAPE[node.tag]
        if (any(child.tag not in children for child in node)
                or not attributes.issuperset(node.attrib)
                or (node.text or "").strip() != ("." if node.tag == "source" else "")
                or (node.tail or "").strip()):
            raise ValueError("Unexpected content in Cobertura report.")
        for key, value in node.attrib.items():
            if key == "filename":
                continue  # Every class was checked against the product sources.
            # CLR names can use '/' for nested types, never as an absolute path.
            if (not re.fullmatch(VALUES.get(key, r"[0-9]+(?:\.[0-9]+)?"), value)
                    or re.search(r"(?:^|[,(<\[./])/", value) or ".." in value):
                raise ValueError("Unexpected metadata in Cobertura report.")


def source_name(filename, package, root):
    # Deterministic builds can use /_/src, local builds can include the whole
    # checkout path. Do not retain either prefix or silently drop unknown files.
    _, found, filename = ("/" + filename.replace("\\", "/")).rpartition(f"/{package}/")
    if not found:
        raise ValueError("Coverage contains an unexpected source path.")
    suffix = filename.split("/")
    if any(part in ("", ".", "..", "obj") or ":" in part for part in suffix):
        raise ValueError("Invalid source path in coverage.")
    relative = Path("src", package, *suffix)
    if ((root / relative).resolve() != root.resolve() / relative
            or relative.suffix != ".cs" or relative.name.endswith((".g.cs", ".g.i.cs"))
            or not (root / relative).is_file()):
        raise ValueError("Coverage references generated or missing source.")
    return relative.as_posix()


def counts(documents):
    # Use Coverlet's method data, not Cobertura's per-line branch nodes.
    # Reachable branches without a matching sequence point still count.
    total = Counter()
    for classes in documents.values():
        for methods in classes.values():
            for method in methods.values():
                hits = method["Lines"].values()
                total["lines-valid"] += len(hits)
                total["lines-covered"] += sum(value > 0 for value in hits)
                for branch in method["Branches"]:
                    if branch["IsReachable"]:
                        total["branches-valid"] += 1
                        total["branches-covered"] += branch["Hits"] > 0
    return total


def ratio(hit, total):
    if not total:
        return "0/0 (n/a)"
    # Match Coverlet's truncation to two decimal places.
    percent = int(hit / total * 10000) / 100
    return f"{hit}/{total} ({percent:.2f}%)"


def summary(directory, root):
    reports = list(directory.rglob(REPORT))
    details = list(directory.rglob("coverage.json"))
    if len(reports) != 1 or len(details) != 1 or reports[0].parent != details[0].parent:
        raise ValueError("Expected one fresh Cobertura and JSON report pair.")
    tree = ElementTree.parse(reports[0])
    coverage = tree.getroot()
    if coverage.tag != "coverage":
        raise ValueError("Expected Cobertura coverage.")
    sources = coverage.find("sources")
    if sources is not None:
        sources.clear()
        ElementTree.SubElement(sources, "source").text = "."

    expected = {p.stem for p in (root / "src").glob("HelmSharp.*/*.csproj")}
    modules = json.loads(details[0].read_text(encoding="utf-8-sig"))
    if not expected or set(modules) != {f"{name}.dll" for name in expected}:
        raise ValueError("Missing or unexpected product assembly.")
    projects = {}
    combined = Counter()
    for package in coverage.findall("packages/package"):
        name = package.attrib["name"]
        if name not in expected or name in projects:
            raise ValueError("Unknown or duplicate assembly.")
        for cls in package.findall("classes/class"):
            cls.set("filename", source_name(cls.attrib["filename"], name, root))
        data = counts(modules[f"{name}.dll"])
        if not data["lines-valid"] and name not in {"HelmSharp.PostRenderer", "HelmSharp.Storage"}:
            raise ValueError("Product assembly has no measured lines.")
        projects[name] = data
        combined.update(data)
    if projects.keys() != expected:
        raise ValueError("Missing product assembly.")
    for key in ("lines-covered", "lines-valid", "branches-covered", "branches-valid"):
        if int(coverage.attrib[key]) != combined[key]:
            raise ValueError(f"Project counts disagree with Cobertura: {key}.")

    check_report(coverage)
    rows = ["| Product assembly | Lines | Branches |", "| --- | ---: | ---: |"]
    for name, data in [("All products", combined), *sorted(projects.items())]:
        label = f"**{name}**" if name in CORE or name == "All products" else name
        lines = ratio(data["lines-covered"], data["lines-valid"])
        branches = ratio(data["branches-covered"], data["branches-valid"])
        rows.append(f"| {label} | {lines} | {branches} |")
    return tree, "\n".join(rows) + "\n"


def collect(directory, *, no_build=False):
    env = dict(os.environ, HELM_SHARP_KIND_TESTS="0")
    for key in ("HELM_CONFIG_HOME", "HELM_CACHE_HOME", "HELM_DATA_HOME", "KUBECONFIG"):
        env[key] = str(directory / key)
    version = subprocess.check_output(["helm", "version", "--short"], text=True, env=env)
    if version.strip().split("+")[0] != "v4.2.2":
        raise ValueError("Install Helm v4.2.2 to include the golden tests.")

    subprocess.run([
        "dotnet", "test", "tests/HelmSharp.Tests/HelmSharp.Tests.csproj",
        "-c", "Release", "-f", "net10.0", "--no-restore",
        *(["--no-build"] if no_build else []),
        "-m:1", "-p:TestTfmsInParallel=false", "--filter", "Category!=Kind",
        "--settings", "scripts/coverage.runsettings", "--collect", "XPlat Code Coverage",
        "--results-directory", str(directory / "results"),
    ], check=True, cwd=ROOT, env=env)
    return summary(directory / "results", ROOT)


def main(*, ci=False):
    output = ROOT / "artifacts/coverage"
    try:
        with TemporaryDirectory() as temp:
            tree, table = collect(Path(temp), no_build=ci)
        if ci and output.resolve() != output:
            raise ValueError("Expected a checkout-local report directory.")
        # The upload must never pick up stale files or follow existing links.
        output.mkdir(parents=True, exist_ok=not ci)
        tree.write(output / REPORT, encoding="utf-8", xml_declaration=True)
        (output / "summary.md").write_text(table, encoding="utf-8", newline="\n")
        print(table)
    except subprocess.CalledProcessError:
        return 1
    except (KeyError, OSError, ValueError, ElementTree.ParseError) as error:
        print(f"Coverage collection failed: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ci", action="store_true",
                        help="Reuse the Release build and require a fresh report directory.")
    sys.exit(main(ci=parser.parse_args().ci))
