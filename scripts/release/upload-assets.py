"""Uploads the packaged assets to the release of one version.

Usage: python scripts/release/upload-assets.py 1.1.9

Assets that are already attached with the same size are skipped, so a retry
after a failed upload does not create duplicates.
"""

import os
import sys

import github_api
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


def main(argv):
    if len(argv) != 1:
        raise SystemExit("Usage: python scripts/release/upload-assets.py <version>")

    version = naming.version_from_tag(argv[0])
    directory = naming.release_directory(version)
    tag = naming.tag_from_version(version)

    release = github_api.release_by_tag(tag)
    if not release:
        raise SystemExit(f"No release for {tag}. Run create-release.py first.")

    release_id = release["id"]
    uploaded = {asset["name"]: asset["size"] for asset in release.get("assets", [])}

    for name in ASSETS:
        path = os.path.join(directory, name)
        if not os.path.exists(path):
            raise SystemExit(f"Missing {path}. Run package.py first.")

        size = os.path.getsize(path)
        if uploaded.get(name) == size:
            print("SKIP", name, size)
            continue

        github_api.upload_asset(release_id, name, path)
        print("UPLOADED", name, size)

    attached = github_api.release_by_tag(tag).get("assets", [])
    print("assets", len(attached), "of", len(ASSETS))


if __name__ == "__main__":
    main(sys.argv[1:])
