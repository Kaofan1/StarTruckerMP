"""Small GitHub API client shared by the release scripts.

The token is read from GITHUB_TOKEN when it is set, otherwise from the git
credential helper, and it is never printed or written anywhere.
"""

import json
import os
import subprocess
import urllib.error
import urllib.request

import naming

API = "https://api.github.com/repos/" + naming.REPOSITORY
UPLOADS = "https://uploads.github.com/repos/" + naming.REPOSITORY


def token():
    from_environment = os.environ.get("GITHUB_TOKEN")
    if from_environment:
        return from_environment.strip()

    credentials = subprocess.run(
        ["git", "credential", "fill"],
        input="protocol=https\nhost=github.com\n\n",
        capture_output=True,
        text=True,
        check=True,
    ).stdout

    for line in credentials.splitlines():
        if line.startswith("password="):
            return line.split("=", 1)[1].strip()

    raise SystemExit("No GitHub token: set GITHUB_TOKEN or sign in with the git credential helper.")


def _headers(content_type=None):
    headers = {
        "Authorization": "Bearer " + token(),
        "Accept": "application/vnd.github+json",
        "User-Agent": "StarTruckerMP-release",
    }
    if content_type:
        headers["Content-Type"] = content_type
    return headers


def call(url, payload=None, method="GET"):
    data = None
    content_type = None
    if payload is not None:
        data = json.dumps(payload).encode("utf-8")
        content_type = "application/json"

    request = urllib.request.Request(url, data=data, method=method, headers=_headers(content_type))
    try:
        with urllib.request.urlopen(request) as response:
            body = response.read()
    except urllib.error.HTTPError as error:
        raise SystemExit(f"{method} {url} failed with {error.code}: {error.read().decode('utf-8', 'replace')}")

    return json.loads(body.decode("utf-8")) if body else None


def upload_asset(release_id, name, path):
    with open(path, "rb") as handle:
        data = handle.read()

    url = f"{UPLOADS}/releases/{release_id}/assets?name={name}"
    request = urllib.request.Request(
        url,
        data=data,
        method="POST",
        headers=_headers("application/octet-stream"),
    )
    try:
        with urllib.request.urlopen(request) as response:
            return json.loads(response.read().decode("utf-8"))
    except urllib.error.HTTPError as error:
        raise SystemExit(f"Uploading {name} failed with {error.code}: {error.read().decode('utf-8', 'replace')}")


def release_by_tag(tag):
    try:
        return call(API + "/releases/tags/" + tag)
    except SystemExit as error:
        if "failed with 404" in str(error):
            return None
        raise
