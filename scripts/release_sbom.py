"""Generate or verify per-package, per-framework CycloneDX inventories offline."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import sys
from tempfile import TemporaryDirectory
from xml.etree import ElementTree
from zipfile import BadZipFile, ZipFile

from jsonschema import Draft7Validator
from referencing import Registry


# CycloneDX/specification 1.6.2, schema/bom-1.6.schema.json (see maintainer guide).
SCHEMA_SHA256 = "18f57f7482593bad9f21b4feed09084640cbeff419d62ad5090c5ceccca5b37d"
PACKAGE_ID = re.compile(r"[A-Za-z0-9_]+(?:[.-][A-Za-z0-9_]+)*")
VERSION = re.compile(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?")
FRAMEWORK = re.compile(r"net[0-9]+\.[0-9]+")


class InventoryError(Exception):
    """Only fixed messages are reported; input metadata may contain local details."""


def require(condition, message):
    if not condition:
        raise InventoryError(message)


def unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "Duplicate entry in dependency evidence.")
        result[key] = value
    return result


def validator(path):
    data = path.read_bytes()
    require(hashlib.sha256(data).hexdigest() == SCHEMA_SHA256, "Unexpected CycloneDX schema.")
    schema = json.loads(data)
    Draft7Validator.check_schema(schema)
    # No reference retrieval: this profile includes neither signatures nor licenses.
    return Draft7Validator(schema, registry=Registry())


def read_package(path, name, version, frameworks, *, symbols=False):
    with ZipFile(path) as package:
        files = package.namelist()
        require(len({entry.casefold() for entry in files}) == len(files), "Duplicate package entry.")
        if symbols:
            expected = {f"lib/{tf}/{name}.pdb" for tf in frameworks}
            require({entry for entry in files if entry.startswith("lib/")} == expected,
                    "Symbol targets do not match restore.")
            for entry in expected:
                with package.open(entry) as stream:
                    require(stream.read(4) == b"BSJB", "Expected portable debug metadata.")
        else:
            assemblies = [entry for entry in files if entry.startswith("lib/") and entry.endswith("/" + name + ".dll")]
            require(sorted(assemblies) == sorted(f"lib/{tf}/{name}.dll" for tf in frameworks)
                    and all(package.getinfo(entry).file_size for entry in assemblies),
                    "Target assemblies do not match restore.")
        specs = [entry for entry in files if entry.lower().endswith(".nuspec")]
        require(specs == [name + ".nuspec"], "Missing or ambiguous package manifest.")
        root = ElementTree.fromstring(package.read(specs[0]))
        require(root.tag.rsplit("}", 1)[-1] == "package", "Invalid package manifest.")
        # The SDK emits different nuspec namespaces for empty dependency groups.
        metadata, = root.findall("{*}metadata")
        package_id, = metadata.findall("{*}id")
        package_version, = metadata.findall("{*}version")
        require(package_id.text == name and package_version.text == version,
                "Packed identity does not match the release.")
        if symbols:
            types, = metadata.findall("{*}packageTypes")
            require([t.get("name") for t in types.findall("{*}packageType")] == ["SymbolsPackage"],
                    "Expected a NuGet symbol package.")
        dependencies, = metadata.findall("{*}dependencies")
        groups = {}
        for group in dependencies:
            target = group.attrib["targetFramework"]
            require(group.tag.rsplit("}", 1)[-1] == "group" and target not in groups,
                    "Invalid dependency group.")
            edges = []
            for dep in group:
                require(dep.tag.rsplit("}", 1)[-1] == "dependency", "Unexpected dependency element.")
                edges.append((dep.attrib["id"], dep.attrib["version"]))
            groups[target] = unique_pairs(edges)
        require(groups.keys() == frameworks, "Packed and restored frameworks differ.")
        return groups


def direct_edges(assets, target):
    # This repository uses plain minimum versions. Reject other range shapes
    # instead of silently treating a constraint as a resolved version.
    packages = assets["project"]["frameworks"][target].get("dependencies", {})
    direct = {}
    for entry in assets["projectFileDependencyGroups"][target]:
        name, minimum = entry.split(" >= ")
        require(name not in direct and VERSION.fullmatch(minimum), "Invalid restore dependency.")
        direct[name] = minimum
    for name, reference in packages.items():
        require(reference["version"] == f"[{direct[name]}, )", "Unsupported package constraint.")
        if reference.get("suppressParent") == "All":
            del direct[name]
    return direct


def graph_for(root, target, assets, manifests, release):
    restored = assets[root]["targets"][target]
    versions = {root.lower(): assets[root]["project"]["version"]}
    for identity in restored:
        name, version = identity.split("/")
        require(PACKAGE_ID.fullmatch(name) and VERSION.fullmatch(version), "Invalid restored identity.")
        require(name.lower() not in versions, "Ambiguous restored package identity.")
        versions[name.lower()] = version

    nodes = {}
    active = set()

    def visit(name, expected):
        require(name not in active, "Cyclic release dependency.")
        if name in nodes:
            require(nodes[name][0] == expected, "Conflicting dependency versions.")
            return

        active.add(name)
        if name == root:
            edges = direct_edges(assets[root], target)
        else:
            # Resolve against this root's target. Project versions in restore
            # predate the release's PackageVersion override used during pack.
            identity = f"{name}/{expected}"
            item = restored[identity]
            kind = "project" if name in assets else "package"
            require(item["type"] == kind and assets[root]["libraries"][identity]["type"] == kind,
                    "Restored dependency type differs from the package graph.")
            edges = item.get("dependencies", {})

        if name in assets:
            require(expected == assets[name]["project"]["version"], "Stale project dependency version.")
            packed = {dep: release if dep in assets else version for dep, version in edges.items()}
            require(packed == manifests[name][target], "Packed dependency group differs from restore.")

        for child, version in edges.items():
            visit(child, version)
        nodes[name] = (expected, sorted(edges))
        active.remove(name)

    visit(root, assets[root]["project"]["version"])
    # A disconnected package is valid only under a private build input.
    private = set()
    direct = assets[root]["project"]["frameworks"][target].get("dependencies", {})
    pending = [name for name, ref in direct.items() if ref.get("suppressParent") == "All"]
    while pending:
        name = pending.pop()
        if name not in private:
            private.add(name)
            item = restored[f"{name}/{versions[name.lower()]}"]
            pending.extend(item.get("dependencies", {}))
    explained = nodes.keys() | private
    require(all(key.split("/")[0] in explained for key in restored),
            "Unexplained dependency in restore evidence.")
    return {name: (release if name in assets else version, children)
            for name, (version, children) in nodes.items()}


def document(root, target, graph):
    refs = {name: f"pkg:nuget/{name}@{version}" for name, (version, _) in graph.items()}

    def component(name):
        return {"type": "library", "name": name, "version": graph[name][0],
                "bom-ref": refs[name], "purl": refs[name]}

    return {
        "bomFormat": "CycloneDX", "specVersion": "1.6", "version": 1,
        "metadata": {
            "component": component(root),
            "properties": [{"name": "helmsharp:targetFramework", "value": target}],
        },
        "components": [component(name) for name in sorted(graph) if name != root],
        "dependencies": [
            {"ref": refs[name], "dependsOn": [refs[child] for child in graph[name][1]]}
            for name in sorted(graph)
        ],
    }


def inventory(src, packages, release, schema, *, check_symbols=False):
    require(VERSION.fullmatch(release), "Expected a normalized release version.")
    projects = sorted(src.glob("HelmSharp.*/*.csproj"))
    require(projects, "No release projects found.")
    require(len({p.stem.lower() for p in projects}) == len(projects), "Duplicate release project.")
    assets = {}
    manifests = {}
    for project in projects:
        name = project.stem
        require(PACKAGE_ID.fullmatch(name) and project.parent.name == name, "Invalid release project.")
        evidence = project.parent / "obj" / "project.assets.json"
        data = json.loads(evidence.read_bytes(), object_pairs_hook=unique_pairs)
        require(data["project"]["restore"]["projectName"] == name and VERSION.fullmatch(data["project"]["version"]),
                "Wrong project restore evidence.")
        targets = data["targets"].keys()
        require(targets and targets == data["project"]["frameworks"].keys()
                and all(FRAMEWORK.fullmatch(tf) for tf in targets), "Unexpected restore targets.")
        assets[name] = data
        manifests[name] = read_package(packages / f"{name}.{release}.nupkg", name, release, targets)
        if check_symbols:
            symbols = read_package(packages / f"{name}.{release}.snupkg", name, release, targets, symbols=True)
            require(symbols == manifests[name], "Package and symbol dependency groups differ.")

    expected = {f"{name}.{release}.nupkg" for name in assets}
    require({p.name for p in packages.iterdir() if p.suffix.lower() == ".nupkg"} == expected,
            "Unexpected or missing release packages.")

    outputs = {}
    for name in sorted(assets):
        for target in sorted(manifests[name]):
            graph = graph_for(name, target, assets, manifests, release)
            bom = document(name, target, graph)
            require(schema.is_valid(bom), "CycloneDX schema validation failed.")
            filename = f"{name}.{release}.{target}.cdx.json"
            outputs[filename] = (json.dumps(bom, indent=2, sort_keys=True) + "\n").encode("utf-8")
    return outputs


def write_or_check(outputs, output, check):
    if check:
        require({p.name for p in output.iterdir()} == outputs.keys() and
                all((output / name).read_bytes() == data for name, data in outputs.items()),
                "Inventory is incomplete or differs from the release graph.")
        return

    require(not output.exists(), "Use a new inventory directory or --check.")
    output.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=output.parent) as staging:
        staged = Path(staging) / "inventory"
        staged.mkdir()
        for name, data in outputs.items():
            (staged / name).write_bytes(data)
        staged.rename(output)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", required=True)
    parser.add_argument("--schema", type=Path, default=Path("artifacts/bom-1.6.schema.json"))
    parser.add_argument("--src", type=Path, default=Path("src"))
    parser.add_argument("--packages", type=Path, default=Path("artifacts/packages"))
    parser.add_argument("--output", type=Path, default=Path("artifacts/sbom"))
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args(argv)
    try:
        outputs = inventory(args.src, args.packages, args.version, validator(args.schema))
        write_or_check(outputs, args.output, args.check)
    except InventoryError as error:
        print(error, file=sys.stderr)
        return 1
    except (OSError, BadZipFile, ElementTree.ParseError, RuntimeError, ValueError, KeyError,
            TypeError, AttributeError):
        print("Missing, invalid or inconsistent release inputs or inventory.", file=sys.stderr)
        return 1
    print(f"Validated {len(outputs)} CycloneDX inventories.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
