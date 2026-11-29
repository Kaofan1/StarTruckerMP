"""Renames every GitHub release to StarTruckerMP plus its published version.

Usage: python scripts/release/rename-releases.py [--dry-run]

The version comes from the tag, so alpha-v1.1.8 becomes StarTruckerMP 1.1.8 and
the old alpha-v104 becomes StarTruckerMP 0.104. Releases that already carry the
right title are left alone, so the script can run after every release.
"""

import sys

import github_api
import naming


def main(argv):
    dry_run = "--dry-run" in argv

    page = 1
    renamed = 0

    while True:
        releases = github_api.call(f"{github_api.API}/releases?per_page=100&page={page}")
        if not releases:
            break

        for release in releases:
            wanted = naming.release_name(release["tag_name"])
            if release["name"] == wanted:
                continue

            print(release["tag_name"], "|", release["name"], "->", wanted)
            if not dry_run:
                github_api.call(
                    f"{github_api.API}/releases/{release['id']}",
                    payload={"name": wanted},
                    method="PATCH",
                )
            renamed += 1

        page += 1

    print("renamed", renamed, "(dry run)" if dry_run else "")


if __name__ == "__main__":
    main(sys.argv[1:])
