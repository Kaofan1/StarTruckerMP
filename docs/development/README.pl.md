# Development

[English](README.md) | **Polski**

StarTruckerMP to solution .NET 10. Launcher jest aplikacją desktopową Avalonia, klient to plugin
BepInEx 6 IL2CPP, serwer to ASP.NET Core, a overlay to przeglądarka CEF w osobnym procesie.

## Układ projektów

| Projekt | Target | Rola |
| --- | --- | --- |
| `StarTruckerMP.Client` | `net10.0`, win-x64 | plugin BepInEx: synchronizacja, czat głosowy, most do overlaya |
| `StarTruckerMP.Server` | `net10.0` | serwer dedykowany, HTTPS API, UI overlaya SvelteKit w `overlay-ui/` |
| `StarTruckerMP.Shared` | `net10.0` | pakiety, DTO i stałe protokołu wspólne dla klienta i serwera |
| `StarTruckerMP.Launcher` | `net10.0-windows` | launcher Avalonia i instalator moda |
| `StarTruckerMP.Overlay.Host` | win-x64 | osobny proces rysujący overlay w grze |
| `StarTruckerMP.Overlay.Browser` | win-x64 | wrapper CEF używany przez host overlaya |
| `StarTruckerMP.Overlay.Core` | `net10.0` | komendy i modele IPC overlaya |
| `StarTruckerMP.Plugin.OldImplementation` | `net10.0` | zarchiwizowany prototyp, trzymany jako referencja |

## Wymagania

- .NET 10 SDK
- Node.js 20 lub nowszy dla `StarTruckerMP.Server/overlay-ui`
- [Inno Setup 6](https://jrsoftware.org/isdl.php) do instalatora Windows
- DLL-e z gry (`Assembly-CSharp.dll`, `UnityEngine.*`, core BepInEx) do kompilacji klienta - patrz
  [docs/ci/self-hosted-runner.md](../ci/self-hosted-runner.md)

## Budowanie

```cmd
:: całe solution (klient wymaga DLL-ek z gry)
dotnet build StarTruckerMP.sln -c Release

:: sam launcher, portable
build-launcher-winx64.cmd

:: launcher i instalator
build-installer-winx64.cmd
```

### Paczka serwera lokalnego

Asset `StarTruckerMP-server-win-x64.zip` z wydania to plik, który launcher rozpakowuje do
`%APPDATA%\StarTruckerMP\server`, a publikuje go workflow CI. Niczego nie trzeba budować ręcznie:
launcher porównuje tag zapisany w tym folderze (`package-tag.txt`) z najnowszym wydaniem i podmienia
pliki, gdy pojawi się nowsza paczka. `server.json`, certyfikat i logi zostają nietknięte, a działający
serwer jest pomijany i aktualizowany przy następnym starcie, bo Windows blokuje jego plik exe.

Do lokalnego sprawdzenia uruchom tę samą publikację co workflow. Korzysta ona z gotowego
`StarTruckerMP.Server\wwwroot`, więc najpierw zbuduj UI overlaya; bez tego pliku serwer wystartuje z
pustą trasą overlaya.

```bash
# UI overlaya (raz przed lokalną publikacją serwera)
cd StarTruckerMP.Server/overlay-ui
npm ci
npm run build

# serwer bez przebudowy UI Svelte
dotnet publish StarTruckerMP.Server/StarTruckerMP.Server.csproj -c Release -r win-x64 \
  --no-self-contained -p:PublishSingleFile=true -p:RunSvelteBuild=false -o ./artifacts/server-win
```

## Wpis Multiplayer w menu głównym

`StarTruckerMP.Client/Patches/MainMenuButtonPatch.cs` klonuje pierwszy `MenuButton` z gry, zmienia
jego etykietę na **Multiplayer** i wstawia kopię bezpośrednio nad **Kontynuuj** (pozycję widoczną jako
**Wczytaj**). Klon zachowuje animacje najechania i wciśnięcia, więc wygląda i zachowuje się jak każdy
inny wiersz. Zapisany w prefabie cel kliknięcia uruchamiałby też nową grę, dlatego patch zastępuje
zdarzenia `m_OnClick` i `Button.onClick` klonu nowym zdarzeniem, które tylko otwiera listę serwerów.
`Panel_Content` układa wiersze przez `LayoutGroup`, więc przycisk zajmuje pierwsze miejsce w menu, a
nie ręcznie wyliczoną wysokość; dzięki temu kolejność jest poprawna także wtedy, gdy gra włączy
Kontynuuj chwilę po pojawieniu się menu. Menu jest najbardziej zmienną częścią gry, więc patch nigdy
nie rzuca wyjątku: `Start` i `RefreshControlVisibility` są patchowane w dwóch osobnych klasach, każda
rejestracja ma własny `try`/`catch`, a przebudowa menu tylko odtwarza przycisk. Gdy nie da się go
dodać, ten sam panel otwiera `F9`, a `[Interface] MenuButton = false` wyłącza wpis.

Panel to zwykły HTML w procesie overlaya, ale serwowany z pętli zwrotnej `TcpListener` uruchamianej
przez plugin (`http://127.0.0.1:<port>/`), a nie z wbudowanego albo `data:` URL, bo host CEF pokazuje
dla nich własną stronę błędu. `[Connection] DirectoryUrl` wybiera katalog, który czyta panel. Wybór
serwera zapisuje `ServerAddress` i `ServerPort` oraz konfigurację pluginu, zamyka panel i otwiera
własną listę zapisów gry, czyli ekran, który pokazuje pozycja **Wczytaj**, więc gracz przechodzi z
listy serwerów prosto do wybranego zapisu; samo połączenie startuje po wczytaniu zapisu.

Pole adresu na dole jest opcjonalne: gdy jest puste, panel czyta `[Connection] DirectoryUrl`, więc pełna
lista pojawia się zaraz po otwarciu panelu. Każdy wiersz pokazuje swoją pozycję na przefiltrowanej
liście, liczbę graczy z ostatniego heartbeatu i ping, który plugin mierzy przez połączenie TCP z portem
serwera.

Lista serwerów i HUD to dwa osobne procesy overlaya, każdy z własną rurą IPC i własnym oknem: przycisk
`Multiplayer` otwiera listę serwerów w jednym, a `F2` włącza w drugim mały panel z nazwą serwera, stanem
połączenia, liczbą graczy online i identyfikatorem sieciowym tego gracza. Panel istnieje tylko w sesji:
w zapisie wczytanym bez Multiplayera i w menu głównym F2 jest ignorowane, zerwane połączenie chowa
panel, a powrót do menu kończy stan sesji, więc kolejny zapis nie odziedziczy starego handshake'a. Obie strony są serwowane przez
plugin i niezależnie od siebie pozostają click-through albo interaktywne, więc otwarcie jednej nigdy nie
podmienia strony drugiej. Nazwa i limit miejsc pochodzą z publicznego endpointu `/status/summary` serwera,
a sam licznik z protokołu, który raportuje każdego podłączonego gracza, więc podczas sesji nigdy go nie brakuje.

## Konwencje

- Nazwa produktu to wszędzie **StarTruckerMP**: foldery, namespace'y, assembly, pliki, assety wydań
  i nazwy plików konfiguracyjnych. Nie wracamy do starej pisowni `StarTruckMP`.
- Nie używamy myślnika em dash w kodzie, komentarzach, dokumentacji ani tekstach UI. Zamiast niego
  jest zwykły myślnik.
- Teksty UI należą do `StarTruckerMP.Launcher/Localization/Strings.cs` i muszą istnieć w angielskim
  i polskim.
- Ustawienia i logi launchera leżą w `%APPDATA%\StarTruckerMP`, zainstalowany launcher w
  `%LOCALAPPDATA%\StarTruckerMP`.

## CI

`.github/workflows/main.yml` ma dwa joby:

| Job | Runner | Wynik |
| --- | --- | --- |
| `launcher` | `windows-latest` | zip launchera i `StarTruckerMP-Setup.exe` |
| `build` | `self-hosted, docker, dotnet10` | klient, overlay i buildy serwera |

Job `build` uruchamia się tylko wtedy, gdy zmienna repozytorium `ENABLE_SELF_HOSTED_BUILD` ma wartość
`true`, a runner z tymi etykietami jest online. Inaczej jest pomijany, a release zawiera wyłącznie
launcher i instalator.

Wydanie zawiera do ośmiu plików:

- `StarTruckerMP-Setup.exe`
- `StarTruckerMP-Launcher-win-x64.zip`
- `StarTruckerMP-bepinex-plugin-win-x64.zip`
- `StarTruckerMP-server-win-x64.zip`
- `StarTruckerMP-server-linux-x64.zip`
- `StarTruckerMP-server-docker.zip`
- `StarTruckerMP-Server-Setup.exe`
- `StarTruckerMP-Server-linux-x64.run`

Każde wydanie zawiera paczkę serwera dla Windows, nawet gdy sam serwer się nie zmienił: launcher
pobiera `StarTruckerMP-server-win-x64.zip` z najnowszego wydania i porównuje tag wydania z plikiem
`package-tag.txt`, więc brak tego assetu zatrzymałby paczkę serwera na starym tagu. Buduj ją z
`-p:Version=<wersja>`, żeby wersja pliku zgadzała się z tagiem.

Tag niesie wersję: `alpha-v1.1.0` to wydanie ze stemplem `1.1.0`, a checker aktualizacji porównuje
je bezpośrednio. Każde wydanie ma tytuł `StarTruckerMP` i opublikowaną wersję, na przykład `StarTruckerMP 1.1.8`,
więc lista nie wraca już do starych nazw `Alpha v0.x`, a źródłem wersji pozostaje tag. Numer poprawki kończy się na 100: po `1.0.100` następna wersja to `1.1.0`, a nie
`1.0.101`. Skrypty budujące przyjmują pełną wersję oraz sam numer builda, który nadal oznacza
`1.0.<numer>`, więc stare polecenia działają bez zmian.

### Skrypty wydania

Skrypty tworzące wydanie leżą w `scripts/release/` i przyjmują wersję jako argument, więc tytułu nie
wpisuje się już ręcznie:

| Skrypt | Zadanie |
| --- | --- |
| `python scripts/release/package.py <wersja>` | pakuje zbudowane pliki do `artifacts/release-<wersja>` |
| `python scripts/release/create-release.py <wersja> [--notes <plik>]` | tworzy wydanie z tagiem `alpha-v<wersja>` i tytułem `StarTruckerMP <wersja>`, a gdy wydanie już istnieje, aktualizuje je |
| `python scripts/release/upload-assets.py <wersja>` | wysyła osiem assetów i pomija te już dołączone |
| `python scripts/release/rename-releases.py [--dry-run]` | przemianowuje każde wydanie na `StarTruckerMP <wersja z tagu>` |

`scripts/release/naming.py` to jedyne miejsce, które zamienia tag na wersję, a wersję na tytuł, i ten
sam wzór stosuje workflow CI, więc wydanie nie wróci już do starych nazw `Alpha v0.x`. Skrypty czytają
token GitHuba z `GITHUB_TOKEN` albo z pomocnika danych logowania gita.

## Dokumentacja

| Temat | English | Polski |
| --- | --- | --- |
| Launcher | [launcher/README.en.md](../launcher/README.en.md) | [launcher/README.md](../launcher/README.md) |
| Hosting serwera | [server-hosting/README.md](../server-hosting/README.md) | [server-hosting/README.pl.md](../server-hosting/README.pl.md) |
