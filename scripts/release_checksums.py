"""Check a prepared local release and produce or verify GNU SHA256SUMS."""

import argparse
import hashlib
from pathlib import Path
import sys
from xml.etree import ElementTree
from zipfile import BadZipFile, ZipFile
from zlib import error as CompressionError

import release_sbom as sbom
from release_sbom import InventoryError, require


def release_files(root):
    packages = root / "packages"
    inventories = root / "sbom"
    files = []
    for folder in (packages, inventories):
        require(not folder.is_symlink() and folder.is_dir(), "Missing or linked artifact directory.")
        for path in folder.iterdir():
            require(not path.is_symlink() and path.is_file(), "Expected regular release files.")
            files.append(path)

    # The inventory validator checks all nupkg names and the exact SBOM set.
    # Require one symbol file per package and nothing else in packages/.
    names = {path.name for path in files if path.parent == packages}
    binaries = {name for name in names if name.endswith(".nupkg")}
    symbols = {name.removesuffix(".nupkg") + ".snupkg" for name in binaries}
    require(binaries and names == binaries | symbols, "Incomplete or unexpected package set.")
    require(all(path.name.endswith(".cdx.json") for path in files if path.parent == inventories),
            "Unexpected inventory file.")
    return sorted(files, key=lambda path: path.relative_to(root).as_posix())


def digests(files):
    result = []
    for path in files:
        with path.open("rb") as stream:
            result.append(hashlib.file_digest(stream, "sha256").hexdigest())
    return result


def manifest(src, root, version, schema):
    files = release_files(root)
    before = digests(files)
    expected = sbom.inventory(src, root / "packages", version, schema, check_symbols=True)
    sbom.write_or_check(expected, root / "sbom", check=True)
    for path in files:
        if path.suffix in (".nupkg", ".snupkg"):
            with ZipFile(path) as archive:
                require(archive.testzip() is None, "Package CRC check failed.")

    # Never bind a newer file to checks performed against an earlier one.
    require(release_files(root) == files and digests(files) == before, "Release changed during validation.")
    return "".join(f"{digest} *{path.relative_to(root).as_posix()}\n"
                   for path, digest in zip(files, before, strict=True)).encode("ascii")


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", required=True)
    parser.add_argument("--src", type=Path, default=Path("src"))
    parser.add_argument("--artifacts", type=Path, default=Path("artifacts"))
    parser.add_argument("--schema", type=Path, default=Path("artifacts/bom-1.6.schema.json"))
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args(argv)
    try:
        data = manifest(args.src, args.artifacts, args.version, sbom.validator(args.schema))
        path = args.artifacts / "SHA256SUMS"
        if args.check:
            # Compare the complete canonical manifest; never open paths taken from it.
            require(not path.is_symlink() and path.is_file() and path.read_bytes() == data,
                    "Checksum manifest is missing or does not match.")
        else:
            with path.open("xb") as output:
                output.write(data)
    except InventoryError as error:
        print(error, file=sys.stderr)
        return 1
    except FileExistsError:
        print("Checksum manifest already exists. Use --check or a new directory.", file=sys.stderr)
        return 1
    except (OSError, EOFError, BadZipFile, CompressionError, ElementTree.ParseError, RuntimeError, ValueError,
            KeyError, TypeError, AttributeError):
        print("Missing or invalid release inputs or output.", file=sys.stderr)
        return 1
    print(f"Validated {len(data.splitlines())} release artifacts.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
