#!/usr/bin/env python3
"""Install the exact official Google Android SDK archives used by Preview 3 mobile CI."""
import argparse
import hashlib
import shutil
import tempfile
import urllib.request
import zipfile
from pathlib import Path

BASE = "https://dl.google.com/android/repository/"
ARCHIVES = (
    ("platform-37.0_r02.zip", "ed8ebf7f8822a4de5686d427f237d2fa30ff7410", "platforms/android-37.0"),
    ("platform-36_r02.zip", "2c1a80dd4d9f7d0e6dd336ec603d9b5c55a6f576", "platforms/android-36"),
    ("build-tools_r37_linux.zip", "70954e99f4c3d9d46ee70fa32624672fe7cd6ebe", "build-tools/37.0.0"),
    ("build-tools_r36.1_linux.zip", "936a0d6bd5ae3e2118a7567dddbc95ff67ed46e9", "build-tools/36.1.0"),
    ("build-tools_r36_linux.zip", "b0b6376977657e8ad9b969bacf4093601da2c6fb", "build-tools/36.0.0"),
    ("platform-tools_r37.0.4-linux.zip", "ea47cb02c83c6194957d618fe62c3d68bccd7f38", "platform-tools"),
)

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    destination = args.destination.resolve()
    destination.mkdir(parents=True, exist_ok=True)
    for filename, digest, relative in ARCHIVES:
        target = destination / relative
        if target.exists():
            raise SystemExit(f"Expected clean SDK destination; refusing overwrite: {relative}")
        with tempfile.TemporaryDirectory(dir=destination) as temp:
            package = Path(temp) / filename
            with urllib.request.urlopen(BASE + filename, timeout=180) as source, package.open("wb") as output:
                shutil.copyfileobj(source, output)
            with package.open("rb") as file:
                if hashlib.file_digest(file, "sha1").hexdigest() != digest:
                    raise SystemExit(f"Google repository checksum mismatch: {filename}")
            target.mkdir(parents=True)
            with zipfile.ZipFile(package) as archive:
                for info in archive.infolist():
                    parts = Path(info.filename).parts
                    if len(parts) < 2:
                        continue
                    if info.filename.startswith("/") or ".." in parts:
                        raise SystemExit("Unsafe archive path")
                    path = target.joinpath(*parts[1:])
                    if info.is_dir():
                        path.mkdir(parents=True, exist_ok=True)
                        continue
                    path.parent.mkdir(parents=True, exist_ok=True)
                    with archive.open(info) as source, path.open("wb") as output:
                        shutil.copyfileobj(source, output)
                    mode = (info.external_attr >> 16) & 0o777
                    if mode:
                        path.chmod(mode)
        print(f"Installed verified {filename} -> {relative}", flush=True)

if __name__ == "__main__":
    main()
