#!/usr/bin/env bash
# Build adapters and actual gallery consumers using only the exact local chart packages.
set -euo pipefail
cd "$(dirname "$0")/.."
[[ -n "${ANDROID_HOME:-}" && -n "${JAVA_HOME_21_X64:-}" ]]
artifact_dir="$PWD/artifacts"
mkdir -p "$artifact_dir"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
export NUGET_PACKAGES="$work/packages"
python3 - "$work/NuGet.Config" "$artifact_dir" <<'PY'
import sys
import xml.etree.ElementTree as ET
root = ET.Element("configuration")
sources = ET.SubElement(root, "packageSources")
ET.SubElement(sources, "clear")
ET.SubElement(sources, "add", key="local", value=sys.argv[2])
ET.SubElement(sources, "add", key="nuget.org", value="https://api.nuget.org/v3/index.json")
mapping = ET.SubElement(root, "packageSourceMapping")
local = ET.SubElement(mapping, "packageSource", key="local")
for pattern in ("NkkinSoft.Charts", "NkkinSoft.Charts.*"):
    ET.SubElement(local, "package", pattern=pattern)
ET.SubElement(ET.SubElement(mapping, "packageSource", key="nuget.org"), "package", pattern="*")
ET.ElementTree(root).write(sys.argv[1], encoding="utf-8")
PY
props=(--disable-build-servers -m:1 -p:UseSharedCompilation=false -p:UseChartPackageReferences=true -p:RestoreConfigFile="$work/NuGet.Config" -p:AndroidSdkDirectory="$ANDROID_HOME" -p:JavaSdkDirectory="$JAVA_HOME_21_X64")
dotnet build src/NkkinSoft.Charts.Android -c Release "${props[@]}"
dotnet pack src/NkkinSoft.Charts.Android -c Release --no-build --no-restore -o "$artifact_dir" "${props[@]}"
dotnet build src/NkkinSoft.Charts.Maui -c Release "${props[@]}"
dotnet pack src/NkkinSoft.Charts.Maui -c Release --no-build --no-restore -o "$artifact_dir" "${props[@]}"
for project in samples/ChartGallery.Android samples/ChartGallery.Maui; do
  dotnet build "$project" -c Debug -f net11.0-android37.0 "${props[@]}"
done
for package in NkkinSoft.Charts NkkinSoft.Charts.Android NkkinSoft.Charts.Maui; do
  args=(artifacts --all-packages --package "$package")
  if [[ -n "${RELEASE_COMMIT:-}" ]]; then args+=(--require-repository-commit "$RELEASE_COMMIT"); fi
  python3 scripts/verify_package.py "${args[@]}"
done
