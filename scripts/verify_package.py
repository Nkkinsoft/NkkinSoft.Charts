#!/usr/bin/env python3
"""Verify exact locally built package content before any release operation."""
import argparse
import hashlib
import struct
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import ZipFile

from project_metadata import ROOT, property_value

PACKAGE_ID = "NkkinSoft.Charts"
TFMS = ("net10.0", "net11.0")


def require(condition, message):
    if not condition:
        raise SystemExit(f"Package verification failed: {message}")


def child(element, name):
    return element.find(f"{{*}}{name}")


def value(element, name):
    node = child(element, name)
    return node.text if node is not None else None


def metadata(package):
    require(package.testzip() is None, "corrupt ZIP entry")
    names = package.namelist()
    require(len(names) == len(set(names)), "duplicate ZIP paths")
    require(all(not name.startswith("/") and ".." not in Path(name).parts and "\\" not in name
                for name in names), "unsafe ZIP path")
    nuspecs = [name for name in names if name.endswith(".nuspec")]
    require(nuspecs == [f"{PACKAGE_ID}.nuspec"], f"unexpected nuspecs: {nuspecs}")
    node = child(ET.fromstring(package.read(nuspecs[0])), "metadata")
    require(node is not None, "missing nuspec metadata")
    return node


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path, help="Directory containing exactly the package pair")
    parser.add_argument("--require-repository-commit", help="Exact immutable commit expected in nuspec")
    parser.add_argument("--allow-unlicensed-draft", action="store_true",
                        help="Local draft smoke testing only; forbidden in release workflow")
    args = parser.parse_args()
    version = property_value("Version")
    require(property_value("PackageId") == PACKAGE_ID and bool(version), "project metadata mismatch")
    filename = f"{PACKAGE_ID}.{version}"
    primary = args.directory / f"{filename}.nupkg"
    symbols = args.directory / f"{filename}.snupkg"
    require(primary.is_file() and symbols.is_file(), "missing exact nupkg/snupkg pair")
    require(sorted(p.name for p in args.directory.glob("*.nupkg")) == [primary.name],
            "unexpected additional primary package")
    require(sorted(p.name for p in args.directory.glob("*.snupkg")) == [symbols.name],
            "unexpected additional symbol package")

    with ZipFile(primary) as package:
        m = metadata(package)
        require(value(m, "id") == PACKAGE_ID and value(m, "version") == version, "ID/version mismatch")
        require(bool(value(m, "authors")) and bool(value(m, "description")), "missing package presentation metadata")
        require(value(m, "readme") == "README.md", "README path metadata mismatch")
        require(value(m, "icon") == "package-icon.png", "icon path metadata mismatch")
        require(value(m, "iconUrl") is None, "deprecated icon URL present")
        require(package.read("README.md") == (ROOT / "README.md").read_bytes(), "README differs from source")
        icon = package.read("package-icon.png")
        require(icon == (ROOT / "assets/package-icon.png").read_bytes(), "icon differs from source")
        require(icon[:8] == b"\x89PNG\r\n\x1a\n" and icon[12:16] == b"IHDR"
                and struct.unpack(">II", icon[16:24]) == (128, 128)
                and icon[25] == 6 and len(icon) < 1024 * 1024, "icon must be 128x128 RGBA PNG under 1 MiB")
        license_node = child(m, "license")
        expression = property_value("PackageLicenseExpression")
        license_file = property_value("PackageLicenseFile")
        require(not (expression and license_file), "ambiguous license")
        allowed = {f"{PACKAGE_ID}.nuspec", "README.md", "package-icon.png",
                   "_rels/.rels", "[Content_Types].xml"}
        if expression:
            require(license_node is not None and license_node.attrib.get("type") == "expression"
                    and license_node.text == expression, "license expression mismatch")
            # An approved license text is always included for offline package consumers.
            require("LICENSE" in package.namelist() and package.read("LICENSE") == (ROOT / "LICENSE").read_bytes(),
                    "approved license text missing or differs")
            allowed.add("LICENSE")
        elif license_file:
            require(license_node is not None and license_node.attrib.get("type") == "file"
                    and license_node.text == license_file, "license file metadata mismatch")
            require(package.read(license_file) == (ROOT / license_file).read_bytes(), "license file differs")
            allowed.add(license_file)
        else:
            require(args.allow_unlicensed_draft and license_node is None,
                    "approved package license required; no publication is allowed for an unsigned licensing decision")
        deps = child(m, "dependencies")
        require(deps is not None, "missing target groups")
        groups = list(deps)
        require({group.attrib.get("targetFramework") for group in groups} == set(TFMS)
                and len(groups) == len(TFMS) and all(len(group) == 0 for group in groups),
                "dependency groups or dependencies changed")
        repository = child(m, "repository")
        require(repository is not None and repository.attrib.get("type") == "git"
                and repository.attrib.get("url") == "https://github.com/Nkkinsoft/NkkinSoft.Charts",
                "repository metadata mismatch")
        if args.require_repository_commit:
            require(repository.attrib.get("commit") == args.require_repository_commit,
                    "repository commit differs from validated release commit")
        dlls = {f"lib/{tfm}/{PACKAGE_ID}.dll" for tfm in TFMS}
        require({n for n in package.namelist() if n.endswith(".dll")} == dlls, "unexpected DLL set")
        for dll in dlls:
            require(package.read(dll)[:2] == b"MZ", "invalid managed PE file")
        allowed |= dlls
        allowed |= {f"lib/{tfm}/{PACKAGE_ID}.xml" for tfm in TFMS}
        require(all(n in allowed or (n.startswith("package/services/metadata/core-properties/") and n.endswith(".psmdcp"))
                    for n in package.namelist()), "unexpected files in primary package")
        print(f"{primary.name}: {primary.stat().st_size:,} bytes; two target DLLs, zero dependencies, verified README/icon/license metadata")
    with ZipFile(symbols) as package:
        m = metadata(package)
        require(value(m, "id") == PACKAGE_ID and value(m, "version") == version, "symbol ID/version mismatch")
        expected = {f"lib/{tfm}/{PACKAGE_ID}.pdb" for tfm in TFMS}
        require({n for n in package.namelist() if n.endswith(".pdb")} == expected, "symbol target mismatch")
        for pdb in expected:
            require(package.read(pdb).startswith(b"BSJB"), "non-portable PDB")
        allowed = expected | {f"{PACKAGE_ID}.nuspec", "_rels/.rels", "[Content_Types].xml"}
        require(all(n in allowed or (n.startswith("package/services/metadata/core-properties/") and n.endswith(".psmdcp"))
                    for n in package.namelist()), "unexpected files in symbol package")
        print(f"{symbols.name}: {symbols.stat().st_size:,} bytes; exact two portable PDBs")
    for p in (primary, symbols):
        print(f"SHA256 {p.name}: {hashlib.sha256(p.read_bytes()).hexdigest()}")


if __name__ == "__main__":
    main()
