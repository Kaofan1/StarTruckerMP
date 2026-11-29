# Development

**English** | [Polski](README.pl.md)

StarTruckerMP is a .NET 10 solution. The launcher is an Avalonia desktop app, the client is a BepInEx 6
IL2CPP plugin, the server is an ASP.NET Core app, and the overlay is a CEF browser hosted in its own
process.

## Project layout

| Project | Target | Purpose |
| --- | --- | --- |
| `StarTruckerMP.Client` | `net10.0`, win-x64 | BepInEx plugin: sync, voice chat, overlay bridge |
| `StarTruckerMP.Server` | `net10.0` | dedicated server, HTTPS API, SvelteKit overlay UI in `overlay-ui/` |
| `StarTruckerMP.Shared` | `net10.0` | packets, DTOs and protocol constants shared by client and server |
| `StarTruckerMP.Launcher` | `net10.0-windows` | Avalonia launcher and mod installer |
| `StarTruckerMP.Overlay.Host` | win-x64 | separate process that draws the in-game overlay |
| `StarTruckerMP.Overlay.Browser` | win-x64 | CEF wrapper used by the overlay host |
| `StarTruckerMP.Overlay.Core` | `net10.0` | overlay IPC commands and models |
| `StarTruckerMP.Plugin.OldImplementation` | `net10.0` | archived prototype, kept for reference |

## Requirements

- .NET 10 SDK
- Node.js 20 or newer for `StarTruckerMP.Server/overlay-ui`
- [Inno Setup 6](https://jrsoftware.org/isdl.php) for the Windows installer
- Game DLLs (`Assembly-CSharp.dll`, `UnityEngine.*`, BepInEx core) to compile the client - see
  [docs/ci/self-hosted-runner.md](../ci/self-hosted-runner.md) (Polish)

## Building

```cmd
:: whole solution (client needs the game DLLs)
dotnet build StarTruckerMP.sln -c Release

:: launcher only, portable
build-launcher-winx64.cmd

:: launcher and installer
build-installer-winx64.cmd
```

### Local server package

The `StarTruckerMP-server-win-x64.zip` release asset is what the launcher unpacks into
`%APPDATA%\StarTruckerMP\server`, and the CI workflow publishes it. Nothing has to be built by hand:
the launcher compares the tag stored in that folder (`package-tag.txt`) with the newest release and
replaces the files when a newer package appears. `server.json`, the certificate and the logs stay
untouched, and a running server is skipped and updated on its next start, because Windows locks the
executable.

For a local check, run the same publish the workflow runs. It reuses `StarTruckerMP.Server\wwwroot`, so
build the overlay UI first; without that file the server starts with an empty overlay route.

```bash
# overlay UI (needed once before a local server publish)
cd StarTruckerMP.Server/overlay-ui
npm ci
npm run build

# server without rebuilding the Svelte UI
dotnet publish StarTruckerMP.Server/StarTruckerMP.Server.csproj -c Release -r win-x64 \
  --no-self-contained -p:PublishSingleFile=true -p:RunSvelteBuild=false -o ./artifacts/server-win
```

## Multiplayer entry in the main menu

`StarTruckerMP.Client/Patches/MainMenuButtonPatch.cs` clones the game's own first `MenuButton`, renames
its label to **Multiplayer** and places the copy directly above **Continue** (the entry the game shows
as **Wczytaj**). The clone keeps the game's hover and press animations, so the entry looks and behaves
like every other row. The prefab's serialised click target would also start a new game, so the patch
replaces the cloned `m_OnClick` and `Button.onClick` events with a fresh event that only opens the
server list. `Panel_Content` positions its rows with a `LayoutGroup`, so the button takes the first
menu slot instead of a hand picked height; that keeps the order right even when the game enables
Continue a moment after the menu appears. The menu is the part of the game most likely to change, so
the patch never throws: `Start` and `RefreshControlVisibility` are patched in two separate classes,
each registration is wrapped in its own `try`/`catch`, and a menu rebuild only recreates the button.
When it cannot be added, `F9` still opens the same panel, and `[Interface] MenuButton = false` turns the
entry off.

The panel is plain HTML inside the overlay process, but it is served from a loopback `TcpListener`
started by the plugin (`http://127.0.0.1:<port>/`) instead of an embedded or `data:` URL, because the
CEF host shows its own error page for those. `[Connection] DirectoryUrl` selects the directory the
panel reads. Picking a server writes `ServerAddress` and `ServerPort`, saves the plugin config, closes
the panel and opens the game's own save list, the screen its **Load** entry shows, so the player goes
from the server list straight to a saved game; the connection itself starts once that save is loaded.
The panel has two tabs: the directory list filters
live by server name, and the by-IP tab takes a host or IP with an optional port (the configured
`ServerPort` is used when the field is empty), so an unlisted server can be picked without its name.
A typed `host:port` is split, and a full URL is reduced to its host.

The address field at the bottom is optional: left empty, the panel reads `[Connection] DirectoryUrl`, so
the full list appears as soon as the panel opens. Each row shows its position in the filtered list,
the player count from the last heartbeat and a ping that the plugin measures with a TCP connect to the
server port.

The server list and the HUD are two separate overlay processes, each with its own IPC pipe and window:
the `Multiplayer` button opens the server list in one, and `F2` toggles the small panel in the other with
the server name, the connection state, the online player count and this player's network id. The panel is a
session board only: F2 is ignored in a save loaded without multiplayer and in the main menu, a dropped
connection hides it, and going back to the main menu ends the session state so the next save cannot
inherit the old handshake.
Both pages
are served by the plugin and keep their click-through or interactive behaviour independently, so opening
one never replaces the page of the other. The name and the capacity come from the public
`/status/summary` endpoint of the server; the count itself comes from the protocol, which reports every
connected player, so it is never missing while the session is up.

## Conventions

- The product name is **StarTruckerMP** everywhere: folders, namespaces, assemblies, files, release
  assets and configuration file names. Do not reintroduce the older `StarTruckMP` spelling.
- Do not use the em dash in code, comments, documentation or UI strings. Use a plain hyphen instead.
- UI text belongs in `StarTruckerMP.Launcher/Localization/Strings.cs` and must exist in both English
  and Polish.
- Launcher settings and logs live in `%APPDATA%\StarTruckerMP`, the installed launcher in
  `%LOCALAPPDATA%\StarTruckerMP`.

## Continuous integration

`.github/workflows/main.yml` has two jobs:

| Job | Runner | Output |
| --- | --- | --- |
| `launcher` | `windows-latest` | launcher zip and `StarTruckerMP-Setup.exe` |
| `build` | `self-hosted, docker, dotnet10` | client, overlay and server builds |

The `build` job only runs when the repository variable `ENABLE_SELF_HOSTED_BUILD` is `true` and a runner
with those labels is online. Otherwise it is skipped and the release contains only the launcher and the
installer.

A release contains up to eight files:

- `StarTruckerMP-Setup.exe`
- `StarTruckerMP-Launcher-win-x64.zip`
- `StarTruckerMP-bepinex-plugin-win-x64.zip`
- `StarTruckerMP-server-win-x64.zip`
- `StarTruckerMP-server-linux-x64.zip`
- `StarTruckerMP-server-docker.zip`
- `StarTruckerMP-Server-Setup.exe`
- `StarTruckerMP-Server-linux-x64.run`

Every release ships the Windows server package, even when the server did not change: the launcher
downloads `StarTruckerMP-server-win-x64.zip` from the newest release and compares the release tag with
`package-tag.txt`, so a missing asset would freeze the server package on an old tag. Rebuild it with
`-p:Version=<version>` so the file version matches the tag.

The tag carries the version: `alpha-v1.1.0` is the release stamped `1.1.0`, and the update checker
compares those two directly. Every release is titled `StarTruckerMP` followed by its published version, for example
`StarTruckerMP 1.1.8`, so the list never falls back to the old `Alpha v0.x` names and the tag stays the
source of the version. A patch number stops at 100: after `1.0.100` the next version is `1.1.0`,
not `1.0.101`. The build scripts accept a full version as well as a plain build number, which still
means `1.0.<number>`, so old commands keep working.

### Release scripts

The scripts that build a release live in `scripts/release/` and take the version as an argument, so
the title is never typed by hand:

| Script | Purpose |
| --- | --- |
| `python scripts/release/package.py <version>` | packs the built binaries into `artifacts/release-<version>` |
| `python scripts/release/create-release.py <version> [--notes <file>]` | creates the release with tag `alpha-v<version>` and title `StarTruckerMP <version>`, or updates it when it exists |
| `python scripts/release/upload-assets.py <version>` | uploads the eight assets and skips the ones already attached |
| `python scripts/release/rename-releases.py [--dry-run]` | renames every release to `StarTruckerMP <version from tag>` |

`scripts/release/naming.py` is the only place that turns a tag into a version and a version into a
title, and the CI workflow uses the same rule, so a release cannot fall back to the old `Alpha v0.x`
names. The scripts read the GitHub token from `GITHUB_TOKEN` or from the git credential helper.

## Documentation

| Topic | English | Polski |
| --- | --- | --- |
| Launcher | [launcher/README.en.md](../launcher/README.en.md) | [launcher/README.md](../launcher/README.md) |
| Server hosting | [server-hosting/README.md](../server-hosting/README.md) | [server-hosting/README.pl.md](../server-hosting/README.pl.md) |
