"""Packs the built binaries into the release asset set.

Usage: python scripts/release/package.py 1.1.9

Reads artifacts/client, artifacts/server-win, artifacts/server-linux,
artifacts/launcher, artifacts/installer and artifacts/server-installer, and
writes the eight release assets into artifacts/release-<version>.
"""

import os
import shutil
import sys
import zipfile

import naming

ASSETS = (
    "StarTruckerMP-Launcher-win-x64.zip",
    "StarTruckerMP-Setup.exe",
    "StarTruckerMP-bepinex-plugin-win-x64.zip",
    "StarTruckerMP-Server-Setup.exe",
    "StarTruckerMP-Server-linux-x64.run",
    "StarTruckerMP-server-win-x64.zip",
    "StarTruckerMP-server-linux-x64.zip",
)

SOURCES = {
    "artifacts/client": "StarTruckerMP-bepinex-plugin-win-x64.zip",
    "artifacts/server-win": "StarTruckerMP-server-win-x64.zip",
    "artifacts/server-linux": "StarTruckerMP-server-linux-x64.zip",
}

FILES = {
    "artifacts/launcher/StarTruckerMP.Launcher.exe": "StarTruckerMP-Launcher-win-x64.zip",
    "artifacts/installer/StarTruckerMP-Setup.exe": "StarTruckerMP-Setup.exe",
    "artifacts/server-installer/StarTruckerMP-Server-Setup.exe": "StarTruckerMP-Server-Setup.exe",
    "artifacts/server-installer/StarTruckerMP-Server-linux-x64.run": "StarTruckerMP-Server-linux-x64.run",
}


def zip_directory(source, target):
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as archive:
        for base, _directories, files in os.walk(source):
            for name in files:
                path = os.path.join(base, name)
                archive.write(path, os.path.relpath(path, source))


def require(path):
    if not os.path.exists(path):
        raise SystemExit(f"Missing {path}. Build it before packaging.")


def main(argv):
    if len(argv) != 1:
        raise SystemExit("Usage: python scripts/release/package.py <version>")

    version = naming.version_from_tag(argv[0])
    output = naming.release_directory(version)
    os.makedirs(output, exist_ok=True)

    for source, name in SOURCES.items():
        require(source)
        zip_directory(source, os.path.join(output, name))

    for source, name in FILES.items():
        require(source)
        if name.endswith(".zip"):
            with zipfile.ZipFile(os.path.join(output, name), "w", zipfile.ZIP_DEFLATED) as archive:
                archive.write(source, os.path.basename(source))
        else:
            shutil.copy2(source, os.path.join(output, name))

    for name in ASSETS:
        print(name, os.path.getsize(os.path.join(output, name)))


if __name__ == "__main__":
    main(sys.argv[1:])
