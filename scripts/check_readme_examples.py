#!/usr/bin/env python3
"""Compile and run every fenced C# README example against the actual local NuGet package."""
import argparse
import re
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path

from project_metadata import ROOT, property_value


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--dotnet", default="dotnet")
    args = parser.parse_args()
    package_dir = args.directory.resolve()
    version = property_value("Version")
    package_id = property_value("PackageId")
    if not version or not package_id or not (package_dir / f"{package_id}.{version}.nupkg").is_file():
        raise SystemExit("Build the exact package before validating README examples.")

    readme = (ROOT / "README.md").read_text(encoding="utf-8")
    snippets = re.findall(r"^```csharp\s*\n(.*?)^```\s*$", readme, re.MULTILINE | re.DOTALL)
    if not snippets:
        raise SystemExit("No fenced C# examples found.")
    imports = set()
    blocks = []
    for index, snippet in enumerate(snippets, 1):
        body = []
        for line in snippet.splitlines():
            if re.fullmatch(r"using [A-Za-z_][\w.]*;", line):
                imports.add(line)
            else:
                body.append(line)
        blocks.append("{\n    Console.WriteLine(\"README example " + str(index) + "\");\n" +
                      "\n".join("    " + line for line in body) + "\n}")
    with tempfile.TemporaryDirectory(prefix="readme-smoke-", dir=package_dir) as folder:
        work = Path(folder)
        root = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
        props = ET.SubElement(root, "PropertyGroup")
        for k, v in {
            "OutputType": "Exe", "TargetFrameworks": "net10.0;net11.0",
            "ImplicitUsings": "enable", "Nullable": "enable", "TreatWarningsAsErrors": "true",
            "RestorePackagesPath": str(work / "packages"),
        }.items():
            ET.SubElement(props, k).text = v
        ET.SubElement(ET.SubElement(root, "ItemGroup"), "PackageReference",
                      Include=package_id, Version=version)
        project = work / "Examples.csproj"
        ET.ElementTree(root).write(project, encoding="utf-8")
        config = ET.Element("configuration")
        sources = ET.SubElement(config, "packageSources")
        ET.SubElement(sources, "clear")
        ET.SubElement(sources, "add", key="exact-local-package", value=str(package_dir))
        config_path = work / "NuGet.Config"
        ET.ElementTree(config).write(config_path, encoding="utf-8")
        (work / "Program.cs").write_text("\n".join(sorted(imports)) + "\n\n" +
                                          "\n\n".join(blocks) + "\n", encoding="utf-8")
        subprocess.run([args.dotnet, "restore", str(project), "--configfile", str(config_path)],
                       check=True, cwd=work)
        for tfm in ("net10.0", "net11.0"):
            subprocess.run([args.dotnet, "run", "--project", str(project), "-c", "Release", "-f", tfm,
                            "--no-restore"], check=True, cwd=work)
            print(f"PASS {len(snippets)} README examples using {package_id} {version} on {tfm}.", flush=True)


if __name__ == "__main__":
    main()
