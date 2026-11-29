"""One place that decides how a release is called.

The tag stays the source of the version: ``alpha-v1.1.8`` is ``1.1.8``, and the
older ``alpha-v104`` was published as ``0.104``. Every release is titled
``StarTruckerMP`` plus that version, so no script can fall back to the old
``Alpha v0.x`` names.
"""

import re

REPOSITORY = "Kaofan1/StarTruckerMP"
TAG_PREFIX = "alpha-v"
PRODUCT = "StarTruckerMP"
SEMANTIC_VERSION = re.compile(r"\d+\.\d+\.\d+")


def version_from_tag(tag):
    """alpha-v1.1.8 is 1.1.8, alpha-v104 is 0.104."""
    value = tag[len(TAG_PREFIX):] if tag.startswith(TAG_PREFIX) else tag
    value = value.lstrip("vV")
    return value if "." in value else "0." + value


def tag_from_version(version):
    """1.1.8 becomes alpha-v1.1.8; anything that is not a version is rejected."""
    version = version.strip()
    if version.startswith(TAG_PREFIX):
        version = version_from_tag(version)
    if not SEMANTIC_VERSION.fullmatch(version):
        raise SystemExit(f"{version!r} is not a semantic version like 1.1.8.")
    return TAG_PREFIX + version


def release_name(version):
    """The title every release carries, for example StarTruckerMP 1.1.8."""
    return PRODUCT + " " + version_from_tag(version.strip())


def release_directory(version):
    return "artifacts/release-" + version


def release_id_path(version):
    return "artifacts/release-" + version + "-id.txt"
