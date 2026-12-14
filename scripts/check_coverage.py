"""Check one serialized product coverage report against the staged floors."""

import argparse
from pathlib import Path
import sys
from xml.etree import ElementTree

import collect_coverage as coverage


# Minimum percentages (lines, branches). See docs/coverage.md for measurements.
ALL = "All products"
FLOORS = {
    ALL: (60, 45),
    "HelmSharp.Engine": (85, 75),
    "HelmSharp.Kube": (72, 68),
    "HelmSharp.Release": (92, 60),
}
METRICS = ("lines", "branches")


def read_cell(cell):
    counts = cell.split(" ", 1)[0]
    covered, total = map(int, counts.split("/"))
    if not 0 <= covered <= total or cell != coverage.ratio(covered, total):
        raise ValueError("Invalid coverage counts or displayed percentage.")
    return covered, total


def read_summary(path, projects):
    rows = path.read_text(encoding="utf-8").splitlines()
    names = [ALL, *sorted(projects)]
    if (rows[:2] != ["| Product assembly | Lines | Branches |", "| --- | ---: | ---: |"]
            or len(rows) != 2 + len(names)):
        raise ValueError("Expected one summary row per product and one total.")
    result = {}
    for name, row in zip(names, rows[2:]):
        label = f"**{name}**" if name in coverage.CORE or name == ALL else name
        if not row.startswith(f"| {label} | ") or not row.endswith(" |"):
            raise ValueError(f"Missing, duplicate or unexpected summary row at {name}.")
        _, lines, branches = row[2:-2].split(" | ")
        result[name] = read_cell(lines), read_cell(branches)
    return result


def read_report(directory, root):
    xml = directory / coverage.REPORT
    table = directory / "summary.md"
    if (directory.is_symlink() or set(directory.iterdir()) != {xml, table}
            or any(p.is_symlink() or not p.is_file() for p in (xml, table))):
        raise ValueError("Expected only coverage.cobertura.xml and summary.md.")

    projects = {p.stem for p in (root / "src").glob("HelmSharp.*/*.csproj")}
    if not (FLOORS.keys() - {ALL}) <= projects:
        raise ValueError("Missing a required core project.")
    rows = read_summary(table, projects)
    report = ElementTree.parse(xml).getroot()
    coverage.check_report(report)
    packages = report.findall("packages/package")
    if (report.tag != "coverage" or len(report.findall("packages")) != 1
            or sorted(p.attrib["name"] for p in packages) != sorted(projects)):
        raise ValueError("Missing, duplicate or unexpected product in Cobertura.")

    for package in packages:
        name = package.attrib["name"]
        if not rows[name][0][1] and name not in {"HelmSharp.PostRenderer", "HelmSharp.Storage"}:
            raise ValueError(f"{name}: missing measured lines.")
        for key, (covered, valid) in zip(("line-rate", "branch-rate"), rows[name]):
            # Coverlet truncates percentages before serializing floating point
            # rates. Rates are only a cross-check, never the input to a gate.
            rate = float(package.attrib[key])
            if not 0 <= rate <= 1 or (valid and abs(rate - covered / valid) > 0.0001 + 1e-12):
                raise ValueError(f"{name}: summary disagrees with Cobertura {key}.")

    for index, metric in enumerate(METRICS):
        # Weight by points, not by the number of assemblies.
        points = [rows[name][index] for name in projects]
        totals = sum(hit for hit, _ in points), sum(valid for _, valid in points)
        xml_totals = tuple(int(report.attrib[f"{metric}-{key}"]) for key in ("covered", "valid"))
        if totals != rows[ALL][index] or totals != xml_totals:
            raise ValueError(f"Project counts disagree with summary or Cobertura {metric} totals.")
    return rows


def main(directory, root=coverage.ROOT):
    try:
        rows = read_report(directory, root)
    except (LookupError, OSError, ValueError, ElementTree.ParseError) as error:
        print(f"Invalid coverage report: {error}", file=sys.stderr)
        return 2

    failed = False
    for name, floors in FLOORS.items():
        for metric, floor, (covered, valid) in zip(METRICS, floors, rows[name]):
            if not valid or 100 * covered < floor * valid:
                failed = True
                print(f"{name} {metric}: {coverage.ratio(covered, valid)}; "
                      f"required >= {floor}%.", file=sys.stderr)
    if failed:
        return 1
    print("Aggregate and core product coverage floors met.")
    return 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", nargs="?", type=Path, default=coverage.ROOT / "artifacts/coverage",
                        help="Directory containing only the two reports from one coverage run.")
    sys.exit(main(parser.parse_args().directory))
