#!/usr/bin/env python3
"""Fail closed unless a newly created canonical preview tag points to the checked-out main tip."""
import json
import os
import re
import subprocess
from pathlib import Path

from project_metadata import ROOT, property_value

REPOSITORY = "Nkkinsoft/NkkinSoft.Charts"
PREVIEW_TAG = re.compile(r"v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)-preview\.(0|[1-9][0-9]*)\Z")


def require(condition, message):
    if not condition:
        raise SystemExit(f"Release rejected: {message}")


def sha(ref):
    return subprocess.check_output(["git", "rev-parse", "--verify", f"{ref}^{{commit}}"], text=True).strip()


def main():
    require(os.environ.get("GITHUB_REPOSITORY") == REPOSITORY, "unexpected repository")
    require(os.environ.get("GITHUB_EVENT_NAME") == "push", "only a tag push is allowed")
    require(os.environ.get("GITHUB_REF_TYPE") == "tag", "not a tag ref")
    tag = os.environ.get("GITHUB_REF_NAME", "")
    require(PREVIEW_TAG.fullmatch(tag), "tag must be vMAJOR.MINOR.PATCH-preview.N")
    ref = f"refs/tags/{tag}"
    require(os.environ.get("GITHUB_REF") == ref, "tag ref mismatch")
    event = json.loads(Path(os.environ["GITHUB_EVENT_PATH"]).read_text(encoding="utf-8"))
    require(event.get("ref") == ref and event.get("created") is True and event.get("deleted") is False,
            "release requires a newly created tag, not a moved or deleted tag")
    require(property_value("PackageId") == "NkkinSoft.Charts", "unexpected package ID")
    version = property_value("Version")
    require(version and tag == "v" + version, "tag/version mismatch")
    require(property_value("PackageLicenseExpression") == "MIT",
            "package license not configured")
    for package in ("NkkinSoft.Charts.Android", "NkkinSoft.Charts.Maui"):
        project = ROOT / "src" / package / f"{package}.csproj"
        require(project.is_file(), f"missing {package} project")
        require(property_value("PackageId", project) == package, f"{package} ID mismatch")
        require(property_value("Version", project) == version, f"{package} version mismatch")
        require(property_value("PackageLicenseExpression", project) == "MIT", f"{package} license mismatch")
    event_sha = os.environ.get("GITHUB_SHA", "")
    require(re.fullmatch(r"[0-9a-f]{40}", event_sha), "invalid event SHA")
    commit = sha("HEAD")
    require(commit == sha(ref) == sha(event_sha), "checkout, tag and event commit differ")
    require(commit == sha("refs/remotes/origin/main"), "tagged commit is not the fetched main tip")
    print(f"Validated {tag} at {commit} (main).")
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
        output.write(f"version={version}\ncommit={commit}\n")


if __name__ == "__main__":
    main()
