#!/usr/bin/env python3
"""Local, throwaway Git fixtures validate release guard without touching GitHub or secrets."""
import json
import os
import shutil
import subprocess
import tempfile
from pathlib import Path

from project_metadata import ROOT


def git(work, *args):
    return subprocess.check_output(["git", "-C", str(work), *args], text=True, stderr=subprocess.DEVNULL).strip()


with tempfile.TemporaryDirectory(prefix="charts-release-guard-") as folder:
    work = Path(folder)
    scripts = work / "scripts"
    scripts.mkdir()
    for name in ("validate_release.py", "project_metadata.py"):
        shutil.copyfile(ROOT / "scripts" / name, scripts / name)
    project = work / "src/NkkinSoft.Charts/NkkinSoft.Charts.csproj"
    project.parent.mkdir(parents=True)
    project.write_text("""<Project><PropertyGroup>
    <PackageId>NkkinSoft.Charts</PackageId><Version>0.1.0-preview.2</Version>
    <PackageLicenseExpression>MIT</PackageLicenseExpression>
    </PropertyGroup></Project>""", encoding="utf-8")
    for package in ("NkkinSoft.Charts.Android", "NkkinSoft.Charts.Maui"):
        path = work / "src" / package / f"{package}.csproj"
        path.parent.mkdir(parents=True)
        path.write_text(project.read_text().replace("NkkinSoft.Charts", package))
    git(work, "init", "-b", "main")
    git(work, "config", "user.name", "Release Guard Fixture")
    git(work, "config", "user.email", "fixture@example.invalid")
    git(work, "add", ".")
    git(work, "commit", "-m", "fixture")
    commit = git(work, "rev-parse", "HEAD")
    tag = "v0.1.0-preview.2"
    ref = f"refs/tags/{tag}"
    git(work, "tag", tag)
    git(work, "update-ref", "refs/remotes/origin/main", commit)
    event_file = work / "event.json"
    output = work / "github-output"
    env = dict(os.environ, GITHUB_REPOSITORY="Nkkinsoft/NkkinSoft.Charts", GITHUB_EVENT_NAME="push",
               GITHUB_REF_TYPE="tag", GITHUB_REF_NAME=tag, GITHUB_REF=ref, GITHUB_SHA=commit,
               GITHUB_EVENT_PATH=str(event_file), GITHUB_OUTPUT=str(output))
    # Test fixture never reads, forwards or needs any secret.
    env.pop("NUGET_API_KEY", None)

    def check(name, success, *, overrides=None, event=None):
        event_file.write_text(json.dumps(event or {"ref": ref, "created": True, "deleted": False}),
                              encoding="utf-8")
        output.unlink(missing_ok=True)
        merged = dict(env)
        merged.update(overrides or {})
        run = subprocess.run(["python3", str(scripts / "validate_release.py")], cwd=work,
                             env=merged, capture_output=True, text=True)
        if (run.returncode == 0) != success:
            raise RuntimeError(f"{name}: unexpected status {run.returncode}: {run.stdout} {run.stderr}")
        if success and output.read_text() != f"version=0.1.0-preview.2\ncommit={commit}\n":
            raise RuntimeError("guard outputs mismatch")
        if not success and output.exists():
            raise RuntimeError("failed validation emitted release outputs")
        print("PASS", name)

    check("exact new preview tag on main", True)
    check("fork repository", False, overrides={"GITHUB_REPOSITORY": "Other/NkkinSoft.Charts"})
    check("pull request", False, overrides={"GITHUB_EVENT_NAME": "pull_request"})
    check("not a tag", False, overrides={"GITHUB_REF_TYPE": "branch"})
    check("non-preview tag", False, overrides={"GITHUB_REF_NAME": "v0.1.0", "GITHUB_REF": "refs/tags/v0.1.0"})
    check("wrong tag ref", False, overrides={"GITHUB_REF": "refs/tags/v9.9.9-preview.9"})
    check("moved tag", False, event={"ref": ref, "created": False, "deleted": False})
    check("deleted tag", False, event={"ref": ref, "created": False, "deleted": True})
    check("wrong version", False, overrides={"GITHUB_REF_NAME": "v0.1.0-preview.3", "GITHUB_REF": "refs/tags/v0.1.0-preview.3"},
          event={"ref": "refs/tags/v0.1.0-preview.3", "created": True, "deleted": False})
    check("invalid event SHA", False, overrides={"GITHUB_SHA": "unsafe"})
    project.write_text(project.read_text().replace("<PackageLicenseExpression>MIT</PackageLicenseExpression>", ""), encoding="utf-8")
    check("missing license", False)
    adapter = work / "src/NkkinSoft.Charts.Android/NkkinSoft.Charts.Android.csproj"
    original = adapter.read_text()
    project.write_text(project.read_text().replace("</PropertyGroup>", "<PackageLicenseExpression>MIT</PackageLicenseExpression></PropertyGroup>"))
    adapter.write_text(original.replace("preview.2", "preview.3"))
    check("adapter version mismatch", False)
    adapter.write_text(original.replace("MIT", "Other"))
    check("adapter license mismatch", False)
    adapter.write_text(original)
    project.write_text(project.read_text().replace("<PackageLicenseExpression>MIT</PackageLicenseExpression>", ""))
    project.write_text(project.read_text().replace("</PropertyGroup>", "<PackageLicenseExpression>MIT</PackageLicenseExpression></PropertyGroup>"),
                       encoding="utf-8")
    git(work, "add", ".")
    git(work, "commit", "-m", "new main")
    newer = git(work, "rev-parse", "HEAD")
    git(work, "update-ref", "refs/remotes/origin/main", newer)
    git(work, "checkout", "--detach", commit)
    check("tag no longer main tip", False)
    git(work, "update-ref", "refs/remotes/origin/main", commit)
    check("event points to another commit", False, overrides={"GITHUB_SHA": newer})
    check("restored exact tag", True)
print("16/16 release guard fixtures passed; no external actions.")
