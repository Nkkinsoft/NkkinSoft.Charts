#!/usr/bin/env python3
"""Reject known duplicate or uncertain package availability before any NuGet push."""
import os
import urllib.error
import urllib.request
from validate_release import PREVIEW_TAG

version = os.environ["RELEASE_VERSION"]
if not PREVIEW_TAG.fullmatch("v" + version):
    raise SystemExit("Invalid preview version")
for package in ("NkkinSoft.Charts", "NkkinSoft.Charts.Android", "NkkinSoft.Charts.Maui"):
    key = package.lower()
    url = f"https://api.nuget.org/v3-flatcontainer/{key}/{version}/{key}.{version}.nupkg"
    try:
        with urllib.request.urlopen(urllib.request.Request(url, method="HEAD"), timeout=30):
            raise SystemExit(f"{package} {version} already exists; investigate before publishing.")
    except urllib.error.HTTPError as error:
        if error.code != 404:
            raise
        print(f"{package} {version}: not present in NuGet flat container")
