<p align="center">
  <img src="frontend/src/assets/RetroArr-Logo.png" alt="RetroArr" width="600" />
</p>

<p align="center">
  <strong>RetroArrNAS — a self-hosted game library manager for your NAS.</strong>
</p>

<p align="center">
  <a href="https://RetroArr.app"><img src="https://img.shields.io/badge/Website-RetroArr.app-6366f1?style=flat-square" alt="Website" /></a>
  <a href="https://opensource.org/licenses/MIT"><img src="https://img.shields.io/badge/License-MIT-yellow.svg?style=flat-square" alt="License" /></a>
  <a href="https://github.com/dviree/RetroArrNAS/pkgs/container/retroarrnas"><img src="https://img.shields.io/badge/Docker-linux%2Famd64-2496ed?style=flat-square&logo=docker&logoColor=white" alt="RetroArrNAS Docker image for Linux amd64" /></a>
  <a href="https://github.com/dviree/RetroArrNAS/actions/workflows/nas-image.yml"><img src="https://github.com/dviree/RetroArrNAS/actions/workflows/nas-image.yml/badge.svg" alt="NAS image build" /></a>
</p>

---

Think Radarr/Sonarr, but for video games. Browse your collection with cover art, fetch metadata, search indexers and follow downloads in one web interface. RetroArrNAS extends [RetroArr](https://github.com/RiDDiX/RetroArr) with NAS import workflows, PlayStation and Switch organization, and recoverable file handling.

[Interface preview](#interface-preview) · [NAS features](#nas-edition-this-fork) · [Quick start](#quick-start) · [All features](#features)

## Interface preview

### Game library

Browse cover art, filter by platform, switch between grid and list views, and scan or refresh metadata from the library.

[![RetroArr game library showing PSP covers, platform filters and scanning controls](docs/screenshots/library.png)](docs/screenshots/library.png)

<details>
<summary><strong>More screenshots: dashboard, game details and download queue</strong></summary>

### Dashboard

Collection totals, recently added games and genre breakdowns in one overview.

[![Dashboard with collection totals, recently added games and top genres](docs/screenshots/dashboard.png)](docs/screenshots/dashboard.png)

### Game details

Cover art, description, platform and rating, with controls for searching, files, local media, installation and export.

[![Game details showing artwork, metadata and file management controls](docs/screenshots/game-details.png)](docs/screenshots/game-details.png)

### Download queue

Queue, history, failed downloads, unmapped items and blacklist in one place.

[![Downloads interface with queue, history, failed and unmapped tabs](docs/screenshots/status.png)](docs/screenshots/status.png)

</details>

*These are the interface screenshots included in this repository. They illustrate the shared RetroArr interface; the running version and theme may differ. Click any image to view it at full size.*

## NAS edition (this fork)

This fork adds what a download-and-sort pipeline on a NAS needs, so no scripts run beside RetroArr. Everything below runs inside the container; nothing that moves or removes files does so before the copy it depends on is verified, and anything removed goes to RetroArr's trash first.

**Import from download folders**
- Watch folders (JDownloader, qBittorrent, others): a release is compared with the library, what is missing is copied in, and the source goes to the trash only when every file is verified in the library. JDownloader's `extracted` folder is looked into: each release in it is its own download
- qBittorrent folders are never changed: the library gets a reflink copy (hardlink when the volumes allow), so seeding goes on
- ZIP/RAR/7z, multi-volume too; only the first volume is unpacked, free space is checked first, nothing is unpacked again when the game is in the library already
- Names come from the AI first (`OPENAI_API_KEY`), then IGDB; release-named entries ("Game.PS5-GROUP") are renamed and get metadata every hour
- PC releases (SteamRIP, FitGirl, …) go to `pc`, never to a store folder
- Missing library entries are relinked every hour when their files moved (a merge, a rename, another platform folder)

**PlayStation 4 / 5**
- The title ID decides the console (PPSA/ECAS → PS5, CUSA → PS4); names from `param.json`/`param.sfo`: `Title [PPSA01234] [v1.2]`
- PS5: images (`.exfat`, `.ffpfsc`), game folders and LZ4 folders in `ps5/`; game PKGs in `ps5/pkg/`; update and DLC PKGs, with the backports, in `PS_BACKPORT_FOLDER`, outside the library. A higher version replaces a lower one in the same format; PKGs are kept beside any other format; LZ4 folders are never replaced
- PS4: every PKG of a game (base, updates, DLC) in one folder, `ps4/<Game> [CUSA01234]/` or the folder that holds the game already
- PS4 base + latest matching update are rebuilt into one game PKG automatically, using a pinned Linux build of [OrbisPkgTool](https://github.com/pearlxcore/OrbisPkgTool). Matching uses the package's own title ID and content ID, not its filename; DLC stays separate. The job starts after two minutes, checks every five minutes, and waits until the inputs have been untouched for ten minutes. It validates the rebuilt package and the published copy before the originals go to the trash. A failed build, changed input or occupied output name keeps the originals. Progress is logged with `[PS4Merge]`. The builder is structurally tested with synthetic packages; installation and play on a physical PS4 still need verification. Originals remain recoverable from the trash.
- Backports (PKGs patched for older firmware) are kept apart in `PS_BACKPORT_FOLDER`, one folder per release, known by name or by their `fakelib` folder; never imported as the game
- Folders named only by a title ID ("PPSA01234-app0-lz4") get the game's name every hour, LZ4 and zstd libraries (`PS_LIBRARY_EXTRA`) too, renamed in place keeping their `-lz4`/`-zstd` ending; every rename is logged to `ps-renames.json`
- A PS game's file list shows its other copies (its PKG, an image)

**Nintendo Switch**
- Base + newest update + every DLC become one NSP, with [nscb_rust](https://github.com/cxfcxf/nscb_rust) (NSP/NSZ/XCI/XCZ in). nscb_rust has no licence, so the image does not ship it: the container fetches the author's release once, checked by its SHA-256. The merged NSP is verified (`lv3`: decryption, signatures, hashes) before it replaces the parts, which go to the trash. Results in `switch-merge.log`
- Every file in the Switch library is verified once with `lv3`, again when it changes; broken files are listed in `switch-verify.log`. Nothing is moved
- Title IDs are read from the NSP's ticket when a file name lacks them

**BIOS / firmware** (off by default)
- `BIOS_SORT=dryrun` lists in `files.log` what it would do and changes nothing; `BIOS_SORT=true` sorts loose files and archives dropped into the BIOS folder into a folder per platform. Folders in the BIOS folder are never touched

**NAS environment**

Every setting below can also be set in RetroArr under Settings > Custom settings by dviree. A value set there wins over the compose file and is kept in `nas-settings.json` in the config folder; an empty field falls back to compose, then to the default. The archive password list is edited on the same page. API keys stay in compose.

| Variable | Default | |
|---|---|---|
| `FILE_ACTIONS` | on (bin auto-empty off) | Imports, moves, naming, cleanup to the configured bin, merges and BIOS sorting run by default. `off`, `false` or `dryrun` logs plans only. A job list (`import`, `cleanup`, `switch`, `ps4merge`, `psnames`, `bios`) enables selected jobs. `on` enables file handling but never automatic bin emptying. Automatic permanent purge requires an explicit `trash` entry (e.g. `on,trash`) and positive trash retention. Manual bin emptying remains available. Operations are recorded in `files.log`. |
| `PS5_EXTRAS_MAX_MB` | `1024` | A PS5 PKG smaller than this, with nothing else telling what it is, is an update or DLC |
| `PS_COMPRESSION_SUFFIX` | `true` | End a compressed PS5 game folder in `-lz4` or `-zstd`; `false` leaves the names alone |
| `TRASH_DAY_FOLDERS` | `true` | Put what goes to the trash in a folder per day (`bin/261104/`); `false` puts it right in the bin |
| `CLEANUP_EMPTY_FOLDERS` | `true` | The cleanup removes empty folders in move-mode download folders; `false` leaves them |
| `ARCHIVE_WAIT_HOURS` | `3` | A rar/7z set in a watch folder is left to JDownloader: RetroArr unpacks it only once it has lain untouched this long and JDownloader has not unpacked it (a folder of the same name with files, such as `extracted/<name>`, is imported instead). A manual import does not wait |
| `ARCHIVE_PASSWORDS`, `ARCHIVE_PASSWORDS_FILE` | -, `archive-passwords.txt` in the config folder | A locked rar/7z is opened as JDownloader does: the passwords in the list (one per line, or `;`-separated in the variable), then what the names hold (a site tag like `[SITE.COM]`, a domain, the release name) |
| `OPENAI_API_KEY`, `OPENAI_MODEL`, `AI_MIN_CONFIDENCE` | off, -, 0.70 | AI naming before IGDB |
| `HARDLINK_ROOT` | - | A mount of the whole volume, for hardlinks/reflinks across shares |
| `PS_IMPORT_FOLDERS` | `true` | Import PS game folders (else they are left for a converter) |
| `PS_PKG_FOLDER` | `pkg` | PS5 PKG folder under `ps5/` |
| `PS_ZSTD_LIBRARY` | `/nas/games/ps5zstd` | Where a zstd-compressed PS5 game (`ampr_zstd-*.pak`) is imported, as `<Game> [ID] [vN]-zstd`, instead of roms/ps5. A compressed game folder always ends in `-lz4` or `-zstd`, by what is in it |
| `PS_LIBRARY_EXTRA` | - | Other PS libraries, comma separated (an LZ4 and a zstd library): only renamed, never filled; a compressed folder (LZ4 or zstd) is never replaced |
| `PS_BACKPORT_FOLDER` | `/nas/games/backport-updates-dlc` | Where PS5 updates, DLC and backports are kept |
| `PS_RENAME` | `true` | Give PS entries that are only a title ID, or a release name, the game's name |
| `PS_EXTRAS_SORT` | `true` | Sorts what lies loose in the backport-updates-dlc folder into its `backport/`, `updates/` and `dlc/` folders; `false` only writes the plan to `files.log` |
| `CLEANUP` | `true` | Sends what RetroArr left behind (its PS/Switch work folders, half-written `.retroarr-*` files in roms) to the trash once untouched for `CLEANUP_DAYS`; `dryrun` only writes the plan to `files.log`, `false` turns it off |
| `CLEANUP_DAYS` | `2` | How long a leftover must be untouched before it goes |
| `CLEANUP_FOLDERS` | empty | More folders whose contents go the same way, separated by `;` (an old tool's work folder, a test folder); the folders themselves stay |
| `PS4_MERGE` | `true` | Merges two roms/ps4 folders of one game into one (a same-size copy goes to the trash); `false` only logs it |
| `PS4_PKG_MERGE` | `true` | Rebuild a matching PS4 base game and latest update into one validated game PKG; `false` disables rebuilding |
| `PS4_PKG_TOOL` | `/opt/ps4pkg/OrbisPkgTool` | Bundled MIT-licensed merger; no proprietary publishing tools required |
| `PS4_PKG_WORK` | `/temp/retroarr-ps4-merge` | Extraction/build workspace; starts only with at least four times the input package sizes free, and the builder checks its actual space needs too |
| `PS_HOLD_FILE` | - | A file that pauses PS imports while it exists |
| `SWITCH_KEYS_FILE` | `/app/config/switch/prod.keys` | Your own keys; merging is off without them |
| `SWITCH_NSCB_RUST`, `SWITCH_NSCB_RUST_URL` | `/app/config/switch/nscb_rust`, pinned release | The merger and where it is fetched from |
| `SWITCH_MERGE_MINUTES` | `30` | How often merges and checks run |
| `SWITCH_WORK` | `/temp/retroarr-switch` | Work folder for merges |
| `BIOS_SORT`, `BIOS_SORT_FOLDER` | off, `/nas/games/bios` | `dryrun` or `true` |

The image is built by [the NAS image workflow](https://github.com/dviree/RetroArrNAS/actions/workflows/nas-image.yml), which also merges upstream changes. Update an existing installation with `docker compose pull` followed by `docker compose up -d`.

## Quick Start

```yaml
# docker-compose.yml
services:
  retroarr:
    image: ghcr.io/dviree/retroarrnas:latest
    container_name: retroarr
    ports:
      - "2727:2727"      # HTTP
      - "2728:2728"      # HTTPS (optional, self-signed cert)
    volumes:
      - ./config:/app/config
      - /your/games/path:/media
      - ./savestates:/app/savestates
    environment:
      - PUID=1000
      - PGID=1000
      - RETROARR_HTTPS_PORT=2728   # remove to disable HTTPS
    restart: unless-stopped
```

```bash
docker compose up -d
```

Open `http://your-ip:2727` (or `https://your-ip:2728`), then **Settings → Metadata** and paste your [IGDB credentials](https://api-docs.igdb.com/#getting-started) (free, Twitch dev account).

## HTTP or HTTPS?

Both are served by the same container. Pick what fits your setup:

- **HTTP on `:2727`**: fine for localhost, or when you already have a reverse proxy (SWAG, Traefik, Caddy, nginx) handling TLS
- **HTTPS on `:2728`**: auto-generated self-signed cert on first start, stored in `config/certs/retroarr.pfx`. Required for threaded emulator cores (PSP, NDS, N64, Saturn, 3DO) when you access the UI from a LAN IP, because browsers only expose `SharedArrayBuffer` on secure origins

If you only plan to proxy through SWAG with a real cert, drop the `2728` line from `ports:` and the `RETROARR_HTTPS_PORT` env var.

## Features

**Library & scanning**
- Identifies files across **170 platforms** from `PlatformDefinitions.cs`: PC, every PlayStation, every Xbox, Nintendo NES through Switch 2, Sega from SG-1000 to Dreamcast, Atari, NEC, Arcade (MAME, FBNeo, CPS, Neo Geo), ScummVM, DOSBox, plus a pile of obscure handhelds and 8-bit computers
- Metadata from **IGDB** (primary), **ScreenScraper** (retro and arcade fallback), **Steam**, and **GOG**
- PlayStation serial extraction (SCES/SCUS/SLUS/SLES/CUSA/PPSA/…) so the title gets cleaned and metadata finds the right entry
- Nintendo Switch Title ID parsing (base vs patch vs DLC via bit flags)
- Region, language and revision tags parsed from filenames
- Multi-file games: `.cue` + `.bin`, `.m3u` for multi-disc, `.gdi` tracks, folder-based PS3/Wii U, `.chd`, `.nsz`/`.xcz`
- Rescan heals wrong platforms by re-reading the path, deduplicates after folder moves

**Downloads & indexers**
- Indexer backends: **Prowlarr**, **Jackett**, **Hydra Launcher**
- Download clients: **qBittorrent**, **Transmission**, **Deluge**, **SABnzbd**, **NZBGet**
- Post-download handler picks the right platform folder, renames, attaches patches/DLC to the right game
- Monitoring (Sonarr/Radarr-style): flag a game — or a whole platform — as monitored, and a background sweep searches your indexers on a schedule and can auto-grab the best-scoring release. Clickable monitor markers sit on the library cards and the game detail page; the platform toggle bulk-applies to every game and sets the default for newly scanned ones

**LanCache**
- Point RetroArr at your [LanCache](https://lancache.net/) under Settings → LanCache; it checks reachability via the cache heartbeat and reconciles your Steam library against it
- Warm the cache with the bundled prefill tools for **Steam**, **Battle.net** and **Epic** ([tpill90](https://github.com/tpill90)'s `*-lancache-prefill`), driven from the UI with a live log. See [LanCache & Prefill](docs/LANCACHE_PREFILL.md)

**Launching**
- Steam and GOG launch directly through their clients when the game is installed there
- Native executable discovery for installed PC games
- Linux: Proton/Wine auto-detection, per-game runner override, Lutris config export, Steam shortcut export, `.desktop` file generation
- macOS: opens via `/usr/bin/open`, delegates to Whisky/CrossOver when present

**Emulation**
- Browser-based retro emulation via [EmulatorJS](https://emulatorjs.org/) with 23 cores wired up: NES, SNES, N64, GB, GBC, GBA, NDS, VB, Genesis, Master System, Game Gear, Saturn, 32X, Sega CD, PS1, PSP, Atari 2600/5200/7800/Lynx/Jaguar, Arcade, PCEngine
- BIOS drop folder at `/app/config/bios`, whitelisted filenames served to EmulatorJS on demand
- Save states: 8 slots per game, upload/download/delete from the UI, stored in `/app/savestates`

**UI & integrations**
- Retro-themed interface with CRT boot animation, platform-accent color tinting, keyboard d-pad navigation
- 7 UI languages (English, German, Spanish, French, Russian, Chinese, Japanese)
- Plugin system: process-isolated, language-agnostic, with circuit breaker and JSON stdin/stdout
- Webhook notifications (Discord-compatible) with in-UI test button
- Nintendo Switch USB transfer via DBI protocol (Python helper ships with the container)
- Real-time scan / download / health status over SignalR, with a LIVE badge in the sidebar

**Storage & deployment**
- Database: **SQLite** (default), **PostgreSQL**, or **MariaDB**. Migration between them is a guided flow in Settings → Database
- Optional **Redis** cache
- Structured logging, per-feature log files, rotation, one-click diagnostics export
- Docker image runs as non-root, has a `HEALTHCHECK`, works on `amd64` + `arm64`

**Security**
- Every stored credential (IGDB, ScreenScraper, download clients, Steam, Prowlarr, Jackett, GOG) encrypted with ASP.NET Data Protection. Plaintext values from older installs get migrated on first save
- API key gate: everything needs `X-Api-Key`, except in the desktop app, where requests that really come from the same machine (loopback socket peer, a `localhost`/loopback `Host` and `Origin`, no proxy headers, not a cross-site browser request) are unauthenticated. Headless and Docker installs never treat a request as local, so a reverse proxy on the same host can't open the API; the UI asks for the key, which is in `apikey.json` in the config folder (path printed at startup). Key is shown and rotatable in Settings → API access
- EmulatorJS static assets and the `/emulator/player` page are exempt from auth, since browsers can't attach API keys to `<script src>` or iframe loads. ROMs, local media and file downloads use short-lived signed links instead of the API key, and rotating the key revokes them
- Without a key, `/api/v3/system/status` (the Docker healthcheck) only answers `{"status":"ok"}`

Deeper reads: [Linux Gaming](docs/LINUX_GAMING.md) · [Plugins](docs/PLUGIN_GUIDE.md) · [Scanner Logic](docs/SCANNING_LOGIC.md) · [Updates & DLC](docs/UPDATES_DLC_GUIDE.md) · [Launcher Specs](docs/LAUNCHER_SPECS.md) · [Installer Logic](docs/INSTALLER_LOGIC.md) · [LanCache & Prefill](docs/LANCACHE_PREFILL.md)

## Installation

### Docker (recommended)

See [Quick Start](#quick-start). HTTP on **2727**, optional HTTPS on **2728**.

<details>
<summary><strong>CasaOS</strong></summary>

**App Store → Custom Install → Import**, then paste:

```yaml
services:
  RetroArr:
    image: ghcr.io/dviree/retroarrnas:latest
    container_name: RetroArr
    network_mode: bridge
    ports:
      - "2727:2727"
      - "2728:2728"
    volumes:
      - /DATA/AppData/RetroArr/config:/app/config
      - /DATA/Media:/media
    environment:
      - DOTNET_RUNNING_IN_CONTAINER=true
      - RETROARR_HTTPS_PORT=2728
      - PUID=1000
      - PGID=1000
    restart: unless-stopped

x-casaos:
  architectures: [amd64, arm64]
  main: RetroArr
  icon: https://raw.githubusercontent.com/RiDDiX/RetroArr/main/frontend/src/assets/app_logo.png
  title:
    en_us: RetroArr
```

</details>

<details>
<summary><strong>Synology / NAS</strong></summary>

**Container Manager → Project → Create**, import the compose template from [`_synology/docker-compose.yml`](_synology/docker-compose.yml), adjust paths, done.

</details>

<details>
<summary><strong>Unraid</strong></summary>

Community Applications template: [`_unraid/retroarr.xml`](_unraid/retroarr.xml). Or add the container by hand with image `ghcr.io/dviree/retroarrnas:latest` and both ports mapped (2727 + 2728).

</details>

<details>
<summary><strong>Behind a reverse proxy (SWAG, Traefik, Caddy, nginx)</strong></summary>

Proxy your HTTPS domain to `http://retroarr:2727`. The container doesn't need its own HTTPS in this case, so drop the `2728` port mapping and the `RETROARR_HTTPS_PORT` env var.

Make sure the proxy forwards WebSocket upgrades (`/hubs/progress`), SignalR needs them. `Upgrade` and `Connection` headers must pass through.

A ready-made SWAG subdomain config ships in [`_swag/retroarr.subdomain.conf`](_swag/retroarr.subdomain.conf). Drop it into `/config/nginx/proxy-confs/` in your SWAG container, point a CNAME at your domain, and restart SWAG.

</details>

### Desktop

Grab the build for your OS from [Releases](https://github.com/RiDDiX/RetroArr/releases):

| OS | File |
|----|------|
| Windows | `RetroArr-Setup.exe` (installer) or portable `.exe` |
| macOS | `RetroArr.app`, universal (Apple Silicon + Intel) |
| Linux | Generic x64 binary |

Desktop mode uses ports `5002-5005` and stores config in `{AppData}/RetroArr/config`. Photino wraps the same Kestrel server in a native window.

### Build from source

Needs [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) and [Node.js 20+](https://nodejs.org/).

```bash
git clone https://github.com/RiDDiX/RetroArr.git
cd RetroArr

# Everything in one shot
docker build -t retroarr:local .

# Or piece by piece
npm install && npm run build
cd src && dotnet build RetroArr.sln -c Release
```

## Configuration

Everything lives under `config/` (Docker: `/app/config`) as JSON files. Nothing needs editing by hand, just use the Settings UI.

| Setting | Where | What |
|---------|-------|------|
| IGDB | Settings → Metadata | Twitch Client ID + Secret (required) |
| ScreenScraper | Settings → Metadata | Optional fallback for retro and arcade |
| Steam | Settings → Steam | API Key + Steam ID for library sync |
| GOG | Settings → GOG | OAuth for GOG Galaxy library |
| Prowlarr / Jackett | Settings → Connections | Indexer URL + API key |
| Download clients | Settings → Download Clients | qBit, Transmission, Deluge, SABnzbd, NZBGet |
| Media library | Settings → Media | Root path to your games |
| Webhooks | Settings → Notifications | Endpoints for library events |
| Database | Settings → Database | Pick SQLite, PostgreSQL or MariaDB, run the migration |
| Cache | Settings → Cache | Redis URL and TTL |
| Logging | Settings → Logging | Levels, rotation, redaction rules |
| LanCache | Settings → LanCache | Cache host/port, reachability check, Steam reconcile, and Steam/Battle.net/Epic prefill ([guide](docs/LANCACHE_PREFILL.md)) |
| Monitoring | Settings → Monitor | Poll interval, score thresholds, and auto-download behavior for monitored games |

**Environment variables**

| Variable | Default | Description |
|----------|---------|-------------|
| `PUID` / `PGID` | `1000` | User and group IDs RetroArr runs as. The container starts as root, hands its config, savestate and prefill folders to this user and then drops to it. Your library and downloads are never chowned. Set `PUID=0` to keep running as root; `user: 0` alone no longer does that. With `cap_drop: ALL` the switch isn't possible; use `user: "1000:1000"` there instead (the LanCache prefill tools only work with 1000 in that mode) |
| `RETROARR_HTTP_PORT` | `2727` | HTTP listen port |
| `RETROARR_HTTPS_PORT` | unset | HTTPS listen port. If unset, HTTPS is disabled |
| `RETROARR_CERT_SAN` | unset | Extra SAN entries (comma-separated) for the auto-generated HTTPS cert, e.g. `IP:192.168.1.10,DNS:retroarr.lan` |
| `RETROARR_TRUSTED_PROXIES` | RFC1918 + loopback | Comma-separated CIDR ranges of reverse proxies whose `X-Forwarded-*` headers should be trusted. Affects the client IP, scheme and host only, never the API key check. Invalid entries are skipped; if none is valid, only loopback is trusted |
| `RETROARR_KEYS_DIR` | `<config>/keys` | Where the Data Protection keys that encrypt stored credentials live. Point it at a separate volume so a copy of the config folder alone can't decrypt them. On first start the existing keys are copied there; delete `<config>/keys` afterwards |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Standard .NET environment flag |
| `RETROARR_EMULATORJS_CDN` | `https://cdn.emulatorjs.org/latest/data` | Base URL EmulatorJS assets/cores are pulled from on cache-miss. Override to pin a version or use a mirror |
| `RETROARR_STEAMPREFILL_BIN` / `RETROARR_BATTLENETPREFILL_BIN` / `RETROARR_EPICPREFILL_BIN` | bundled `/opt/*prefill/*` | Override the path to a prefill binary (advanced; the image bundles them by default) |

**Docker volumes**

| Path | Description |
|------|-------------|
| `/app/config` | All config, database, logs, EmulatorJS assets, certs, and prefill-tool sessions/state |
| `/media` | Your game library root |
| `/app/savestates` | EmulatorJS save states (optional, separate volume keeps them out of backups) |
| `/downloads` | Where download clients drop files (optional) |

**External database (PostgreSQL / MariaDB)**

SQLite needs no setup. For PostgreSQL or MariaDB, create an empty database owned by (or fully granted to) the RetroArr user; RetroArr creates its tables on first start.

```sql
-- PostgreSQL. On 15+ "GRANT ALL ON DATABASE" is not enough, the user needs CREATE on schema public.
CREATE ROLE retroarr LOGIN PASSWORD 'change-me';
CREATE DATABASE retroarr OWNER retroarr;

-- MariaDB / MySQL
CREATE DATABASE retroarr CHARACTER SET utf8mb4;
CREATE USER 'retroarr'@'%' IDENTIFIED BY 'change-me';
GRANT ALL PRIVILEGES ON retroarr.* TO 'retroarr'@'%';
```

To move an existing library: Settings → Database, pick the type, fill in the connection, **Test Connection**, then **Migrate** and restart. **Save** alone switches to the new database empty. The SQLite file stays as it was (plus a backup next to it), so switching back to SQLite returns you to the state before the migration.

The settings live in `config/database.json`. `Type` is `0` (SQLite), `1` (PostgreSQL) or `2` (MariaDB), the names work too:

```json
{ "Type": 1, "Host": "postgres", "Port": 5432, "Database": "retroarr", "Username": "retroarr", "Password": "change-me", "UseSsl": false }
```

If the database can't be set up at startup, the reason is shown under Settings → Database and in `config/logs/app.log`.

## Development

```bash
npm run lint                                          # Frontend lint
npm run build                                         # Frontend build
cd src && dotnet build RetroArr.sln -c Release        # Backend build
cd src && dotnet test RetroArr.Core.Test -c Release   # NUnit test suite
docker build -t retroarr:local .                      # Full image
```

### Project layout

```
src/
├── RetroArr.Host         # Kestrel server + Photino desktop wrapper
├── RetroArr.Api.V3       # REST controllers (33 of them)
├── RetroArr.Core         # Business logic, services, models
├── RetroArr.Core.Test    # NUnit tests
├── RetroArr.Common       # Shared utilities
├── RetroArr.Http         # HTTP client helpers
├── RetroArr.SignalR      # Real-time hub
└── RetroArr.UsbHelper    # Switch USB transfer helper
frontend/
├── src/pages/            # React pages
├── src/components/       # Reusable components
└── src/i18n/             # Translations (7 languages)
```

## Contributing

Bug, idea, feature request? [Open an issue](https://github.com/RiDDiX/RetroArr/issues). PRs welcome.

## Support

RetroArr is free and open source. If it is useful to you, you can support its development:

[![GitHub Sponsors](https://img.shields.io/badge/GitHub-Sponsors-db61a2?style=for-the-badge&logo=githubsponsors&logoColor=white)](https://github.com/sponsors/RiDDiX)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-0070ba?style=for-the-badge&logo=paypal&logoColor=white)](https://www.paypal.me/RiDDiX93)
[![Ko-fi](https://img.shields.io/badge/Ko--fi-Buy%20me%20a%20coffee-ff5e5b?style=for-the-badge&logo=ko-fi&logoColor=white)](https://ko-fi.com/riddix)

## License

MIT, see [LICENSE](LICENSE).

## Disclaimer

RetroArr is for personal library management and educational use. Not affiliated with any game platform, publisher, or metadata provider. You're responsible for complying with local copyright law. See [DISCLAIMER.md](DISCLAIMER.md).

---

<p align="center"><sub>Made by <a href="https://github.com/RiDDiX">RiDDiX</a></sub></p>
