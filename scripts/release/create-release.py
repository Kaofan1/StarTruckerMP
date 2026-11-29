"""Creates the GitHub release for a version.

Usage: python scripts/release/create-release.py 1.1.9 [--notes release-notes.md]

The tag is alpha-v<version> and the title is StarTruckerMP <version>, both from
naming.py, so a release can never be published under an old Alpha v0.x name.
Running it again for the same version updates the existing release instead of
failing.
"""

import os
import sys

import github_api
import naming


def default_body(version, tag):
    return f"""StarTruckerMP {version}

- Wydanie StarTruckerMP w wersji {version}.
- Nazwa wydania pochodzi z tagu {tag}, wiec nie rozjezdza sie z opublikowana wersja.

StarTruckerMP {version}

- Release {version} of StarTruckerMP.
- The title comes from the {tag} tag, so it cannot drift from the published version.
"""


def main(argv):
    arguments = list(argv)
    notes = None
    if "--notes" in arguments:
        index = arguments.index("--notes")
        notes = arguments[index + 1]
        del arguments[index:index + 2]

    if len(arguments) != 1:
        raise SystemExit("Usage: python scripts/release/create-release.py <version> [--notes <file>]")

    version = naming.version_from_tag(arguments[0])
    tag = naming.tag_from_version(version)
    name = naming.release_name(version)

    if notes:
        if not os.path.exists(notes):
            raise SystemExit(f"Missing notes file {notes}.")
        with open(notes, encoding="utf-8") as handle:
            body = handle.read()
    else:
        body = default_body(version, tag)

    payload = {
        "tag_name": tag,
        "target_commitish": "main",
        "name": name,
        "body": body,
        "draft": False,
        "prerelease": False,
    }

    existing = github_api.release_by_tag(tag)
    if existing:
        release = github_api.call(
            f"{github_api.API}/releases/{existing['id']}",
            payload={"name": name, "body": body},
            method="PATCH",
        )
    else:
        release = github_api.call(github_api.API + "/releases", payload=payload, method="POST")

    print("id", release["id"])
    print("tag", release["tag_name"])
    print("name", release["name"])

    os.makedirs("artifacts", exist_ok=True)
    with open(naming.release_id_path(version), "w", encoding="utf-8") as handle:
        handle.write(str(release["id"]))


if __name__ == "__main__":
    main(sys.argv[1:])
