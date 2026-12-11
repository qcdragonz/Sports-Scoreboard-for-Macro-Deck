# Sports Scoreboard

A Macro Deck 3 plugin for following live scores across NHL, NBA, MLB and Soccer. The packaged identity
remains the existing `com.example.hockey-live-scores` id for backward compatibility.

**Game Center status: the product is branded Sports Scoreboard. NHL, NBA, MLB and Soccer are implemented
using the same Sports Scoreboard widget and native Sports Center, and selecting a game row opens Game
Center with a provider-sourced scoring timeline, assists where the source supplies them, period/quarter/
inning/minute, score after each event, live refresh, deduplication and paging. The plugin id and widget
type id are unchanged, so existing saved widgets keep working. The artifact declares `linux-x64` and
`arch-x64` (staged from one `linux-x64` publish) and is installed and healthy in the active Macro Deck
3.0.4 installation for owner testing. NFL remains intentionally unimplemented. The artifact is
unsigned and is distributed through the public source repository and the `v0.1.0` GitHub community
release, not as a signed Store package.**

**Current release status: `v0.1.0` community release (Phase 18.4 build), installed for owner testing.
The GitHub repository is public and the `v0.1.0` GitHub Release is published at
https://github.com/qcdragonz/Sports-Scoreboard-for-Macro-Deck/releases/tag/v0.1.0 with the
installable package and a release bundle containing the license files. The plugin has not been
submitted to or approved by the Macro Deck Store, and no Discord announcement has been made. The
package remains unsigned.**

**Creator:** QcDragonz  
**GitHub:** https://github.com/qcdragonz  
**Discord:** QcDragonz

The packaged artifact is unsigned and installs through Macro Deck's normal local-install confirmation.
Signing is not required for local installation. The installable package in this repository is
`release/Sports-Scoreboard-0.1.0.macroDeckPlugin`; the same file is attached to the `v0.1.0` GitHub
Release. The unsigned warning is expected and the plugin stays marked unverified. See
[Installing the packaged artifact](#installing-the-packaged-artifact).

## At a glance

| Item | Value |
| --- | --- |
| Display name | Sports Scoreboard |
| Product description | Scores, schedules and game status |
| Plugin id | `com.example.hockey-live-scores` (**provisional, unchanged**) |
| Version | `0.1.0` (**provisional**) |
| Target framework | `net10.0` |
| Runtime identifiers | `linux-x64` and `arch-x64` (same IL, staged from one `linux-x64` publish) |
| Deployment | Framework-dependent (`dotnetVersion` `10.0`) |
| Macro Deck compatibility | `>=3.0.0-0` |
| Macro Deck SDK/packages | `3.1.0`, pinned, no floating versions |
| Installation | Local `.macroDeckPlugin` with the host's unsigned-plugin confirmation |
| Configuration | Optional featured game; per-widget sport (NHL, NBA, MLB or Soccer), teams, Soccer competition/season, game states and display options |
| Widget | Sports Scoreboard; daily multi-game list or single-team recent/next schedule, responsive to tile size |
| Sport identity | Five original full-colour symbols: NHL puck, NBA basketball, MLB baseball, Soccer ball and neutral Sports Center trophy; no official league marks or team logos |
| Plugin icon | `Assets/icon.svg` is a provisional puck icon, not final plugin branding |
| Data-source view | Small information control in the Sports Center and Game Center headers; verified provider, endpoint, disclosure and real snapshot state |
| Expanded view | Native Sports Center dialog; select a game to open Game Center with its detailed scoring timeline |
| Game Center refresh | 15 s for live NHL/NBA/MLB, 20 s for Soccer; stale retention, deduplication and 8 events per page |
| Game Center detail sources | NHL `gamecenter/{id}/play-by-play`, NBA `summary?event=`, MLB `v1.1/game/{id}/feed/live`, OpenLigaDB `getmatchdata/{id}` |
| NHL daily data | `GET https://api-web.nhle.com/v1/score/{YYYY-MM-DD}`; explicit date, never `/score/now` |
| NBA daily data | `GET https://site.api.espn.com/apis/site/v2/sports/basketball/nba/scoreboard?dates=YYYYMMDD` (undocumented/unsupported) |
| MLB daily data | `GET https://statsapi.mlb.com/api/v1/schedule?sportId=1&date=YYYY-MM-DD&hydrate=team,linescore` (official MLB Stats API) |
| Soccer data | `getavailableleagues/{season}`, `getavailableteams/{shortcut}/{season}`, `getmatchdata/{shortcut}/{season}`, `getlastchangedate/{shortcut}/{season}/{group}` on `https://api.openligadb.de` (OpenLigaDB, ODbL 1.0) |
| Test framework | xUnit v3 `4.0.4` on Microsoft.Testing.Platform |
| Languages | English (`en`) |

Creator identity is QcDragonz (GitHub profile: https://github.com/qcdragonz; Discord: QcDragonz). The
source repository is public and contains the source, documentation, screenshots and installable
package. The `v0.1.0` GitHub Release is also published with the package and a release bundle. The
package is unsigned and no Store publisher registration is claimed. See
[Provisional metadata and publication warnings](#provisional-metadata-and-publication-warnings).

## Screenshots

The refreshed gallery reflects the Phase 18.4 build and documents the same plugin in both clients.
Every screenshot is labelled with one of three provenances:

- **Macro Deck Android App — Fire HD 10** — device captures from the Companion app.
- **Macro Deck Web Client — Browser** — captured in a browser against the local Web Client. The Web
  Client renders the Sports Center, Game Center and source panels as floating modals over the deck;
  the Android app uses full-screen dialogs.
- **Native Macro Deck Renderer — Static Preview Fixture** — rendered read-only from the shipped 0.1.0
  package to show responsive layouts. These are not screenshots of either client.

Android app captures:

- `screenshots/android-deck.png` — sanitized deck crop (personal weather location and device name
  removed); live WSH–VAN and completed NHL finals
- `screenshots/android-team-tile.png` — single-team 3×1 tile
- `screenshots/android-sports-center.png` — Sports Center, NHL finals only
- `screenshots/android-game-center-nhl.png` — NHL Game Center, New Jersey at NY Rangers, 9–2
- `screenshots/android-game-center-nba.png` — NBA Game Center, Miami at Indiana
- `screenshots/android-source-panel-nhl.png`, `screenshots/android-source-panel-nba.png`,
  `screenshots/android-source-panel-soccer.png` — provider source panels and attribution

Web Client captures:

- `screenshots/web-client-deck.png` — Sports Scoreboard area of the deck (personal weather and device
  tiles cropped out)
- `screenshots/web-client-team-tile.png` — single-team 3×1 tile as rendered by the Web Client
- `screenshots/web-client-sports-center.png` — Sports Center, NHL finals only, floating dialog
- `screenshots/web-client-game-center-nhl.png` — NHL Game Center, New Jersey at NY Rangers
- `screenshots/web-client-game-center-nba.png` — NBA Game Center, Miami at Indiana
- `screenshots/web-client-source-nhl.png`, `screenshots/web-client-source-nba.png`,
  `screenshots/web-client-source-soccer.png` — the same provider panels in the Web Client

Native renderer and artwork:

- `screenshots/renderer-layouts-all-six.png` — all six layouts: 1×1, 1×2, 2×1, 2×2, 3×1 and 3×2
- `screenshots/renderer-layouts-1x1-1x2.png`, `screenshots/renderer-layouts-2x1-3x1.png` — layout
  detail
- `screenshots/renderer-team-tile-2x1.png`, `screenshots/renderer-team-tile-3x1.png` — individual
  current layouts
- `screenshots/sport-icons-contact-sheet.png` — the five original symbols
- `screenshots/gallery-contact-sheet.png` — the full gallery in five sections, with Android/Web
  side-by-side comparisons

The Android deck, Sports Center, Game Centers and source panels are real captures from the running
Phase 18.4 build. The Web Client captures show the same profile and provider data in the browser. The
web profile contains only the 3×1 single-team layout; the other single-team sizes exist in the native
renderer only. The renderer images use the saved preview fixture and are layout demonstrations, not
live-data claims. Soccer had no fixtures on the capture date and MLB is in its off-season, so no
populated MLB or Soccer game screenshot is presented.

Historical phase sections below refer to development evidence under `artifacts/` in the original working
copy. That evidence is not part of this handoff repository. The installable package in this repository
is `release/Sports-Scoreboard-0.1.0.macroDeckPlugin`; the `v0.1.0` GitHub Release also provides it as a
download.

## NFL / American Football

NFL is not included in this release. It was investigated during development, but no production data
provider was approved.

Several technically viable data sources exist. A future maintainer could add NFL support after
resolving provider licensing, API access, key management and ongoing costs.

See [docs/NFL-FEASIBILITY.md](docs/NFL-FEASIBILITY.md) for the research and provider comparison.
NFL is not a promised feature and this documentation does not create a support obligation for the
original contributor.

## Sport identity and data sources

The four supported sports use original full-colour symbols: a hockey puck (NHL), a basketball (NBA), a
baseball (MLB) and a soccer ball (Soccer). The Sports Center adds a neutral trophy, making five
original symbols in total. They are not official league logos and do not use team crests, mascots or
provider artwork. The SVG sources and the 256-pixel PNG renditions live in
`src/HockeyLiveScores/Assets/SportIcons/`; the PNGs are embedded in the plugin and registered locally,
with no remote image dependency. If a host cannot register the images, the text identity remains. See
[docs/ASSET-LICENSES.md](docs/ASSET-LICENSES.md).

The Sports Center header uses the neutral trophy; the Game Center header uses the current sport symbol. Both have a small information control.
It opens a compact source view with the verified provider, endpoint, official/third-party status,
required attribution and the current live, cached or temporarily unavailable state. The last
successful refresh time is shown only when the provider snapshot actually carries one; the view adds
no polling or provider request.

| Sport | Provider | Disclosure |
| --- | --- | --- |
| NHL | NHL Stats API | Official NHL data source |
| NBA | ESPN data services | Third-party ESPN data service; the endpoint is undocumented and is not an official public developer API |
| MLB | MLB Stats API | Official MLB data source |
| Soccer | OpenLigaDB | OpenLigaDB data source, with ODbL 1.0 attribution; the licence covers database data only and does not grant rights to club crests or other artwork |

A widget with exactly one selected team shows that team's latest completed result and next scheduled
fixture, plus a live game when one exists. It does not depend on today's date; a day with no game still
shows the surrounding schedule. Multi-team widgets keep the daily shared scoreboard.

The single-team tile is responsive to its actual grid box: 1×1 shows one dominant focused game; 1×2
uses a tall team-led composition with a large next/live block and a separate latest-result block; 2×1
uses a 3/4/5 identity/result/next grid with centred score blocks; 3×1 uses a 2/4/6 identity/result/next
grid, larger typography, a previous-result subline and full next date/time; 2×2 shows a balanced result
list; and 3×2 or larger shows more recent results.
Type sizes, padding, orientation and row count change with the box; lower-priority rows are dropped
before essential text becomes unreadable.

The plugin does not claim endorsement, sponsorship or partnership with any league or provider.

## Layout

```
Directory.Build.props        shared build settings and the local SDK workaround
Directory.Packages.props     exact NuGet versions for every Macro Deck and test package
global.json                  opts `dotnet test` into the Microsoft.Testing.Platform runner
HockeyLiveScores.slnx        solution file for the plugin and test projects
NuGet.config                 nuget.org only
README.md                    this file
LICENSE                      MIT license for the plugin source code
THIRD-PARTY-NOTICES.md       licenses for shipped and test-only third-party packages
LICENSES/Apache-2.0.txt      Apache License 2.0 text for the third-party assemblies
docs/ASSET-LICENSES.md       original sport-symbol and data-source licence notes
docs/NFL-FEASIBILITY.md      informational NFL provider research (NFL is not implemented)
src/HockeyLiveScores/
  Assets/icon.svg            provisional placeholder icon
  Assets/SportIcons/         original SVG sources and 256-pixel PNG renditions for the four sports and the Sports Center trophy
  HockeyLiveScores.csproj    plugin project
  Localization/Strings.resx  English default-culture strings
  Nhl/                       Phase 2 NHL data layer plus the daily score response
  Nba/                       ESPN NBA scoreboard client and response models
  Mlb/                       MLB Stats API client and response models
  Soccer/                    OpenLigaDB client and response models
  Sports/                    shared sport contracts, registry, NHL/NBA/MLB catalogs and providers,
                             Soccer competition catalog and competition-aware provider
  Runtime/                   snapshot store, coordinator, policy, persistence, actions, variables,
                             config flow, settings parser, team catalog, scoreboard service/widget,
                             per-widget configuration model, the Sports Center dialog view, original
                             sport artwork registration and the provider source-information view
  PluginIntegration.cs       lifecycle, config provider, variables, actions, widget and UI provider
  Program.cs                 official host builder entry point and dependency injection
  AssemblyInfo.cs            exposes internals to the test project for UI tests
  macrodeck-build.json       linux-x64 publish/pack target
  manifest.json              plugin identity, entrypoint and compatibility
tests/HockeyLiveScores.Tests/
  *.Tests.cs                 synthetic-fixture unit and integration tests
  SyntheticNhlJson.cs        JSON fixtures written for this repository
  SyntheticNhlModels.cs      model builders for resolver, formatter and coordinator tests
  NbaProviderTests.cs        synthetic ESPN NBA fixtures, client, service and registry tests
  MlbProviderTests.cs        synthetic MLB Stats fixtures, client, service and situation tests
  SoccerProviderTests.cs     synthetic OpenLigaDB fixtures, catalog, client, polling and result tests
  StubHttpMessageHandler.cs  in-memory HTTP transport
  TestSupport.cs             manual clock, scripted NHL client and test helpers
  HostFakes.cs               minimal host context and variable API fakes
```

## Requirements

- .NET SDK 10.0
- Macro Deck 3.x for running the plugin against a real host (building and packing do not need it)
- `MacroDeck.Plugin.Cli` `3.1.0` for packing, validation, inspection and conformance testing

Install the CLI at the exact version used for validation:

```bash
dotnet tool install --global MacroDeck.Plugin.Cli --version 3.1.0
```

### Local SDK note

Phases 1 through 5 were built with the Arch-packaged .NET SDK `10.0.114` on the host's `arch-x64` RID. That package
does not install the `Microsoft.AspNetCore.App` targeting pack, so restore initially failed with
`NETSDK1226` before NuGet could download the pack. `Directory.Build.props` sets
`AllowMissingPrunePackageData=true` to suppress that specific missing-prune-data error. It changes no
package version and no published file. Remove the property when building on a complete SDK installation
that ships the ASP.NET Core targeting pack and its prune data.

## Build and test

```bash
dotnet restore HockeyLiveScores.slnx
dotnet build HockeyLiveScores.slnx -c Release --no-incremental -p:TreatWarningsAsErrors=true
dotnet test --solution HockeyLiveScores.slnx -c Release --no-build --no-restore
```

`global.json` selects `Microsoft.Testing.Platform` for `dotnet test`, which is required by xUnit v3 on
the .NET 10 SDK. Pass the solution with `--solution` in this mode.

The ordinary test run uses only synthetic fixtures and an in-memory `HttpMessageHandler`. It makes no
network request and needs no credentials. `LiveSmokeTests` is marked `Skip` and is never part of the
default run.

The build uses the central package versions in `Directory.Packages.props`. Every Macro Deck package is
pinned to `3.1.0`; test-only packages are pinned to exact versions; there are no floating versions. The
test packages are referenced only by `HockeyLiveScores.Tests` and never ship in the plugin artifact.

## Pack, validate and inspect

```bash
# Without --rid the builder builds every RID declared in manifest.json / macrodeck-build.json.
macrodeck-plugin build --source src/HockeyLiveScores --output ./release

# The builder names the package from the plugin id; rename it to the product filename.
mv ./release/com.example.hockey-live-scores-0.1.0.macroDeckPlugin \
   ./release/Sports-Scoreboard-0.1.0.macroDeckPlugin

macrodeck-plugin validate --artifact ./release/Sports-Scoreboard-0.1.0.macroDeckPlugin
macrodeck-plugin inspect --artifact ./release/Sports-Scoreboard-0.1.0.macroDeckPlugin
macrodeck-plugin test --artifact ./release/Sports-Scoreboard-0.1.0.macroDeckPlugin \
  --report markdown --output /tmp/hockey-live-scores-conformance-artifact.md
```

Run the conformance suite against the project:

```bash
macrodeck-plugin test --project src/HockeyLiveScores --report markdown --output /tmp/hockey-live-scores-conformance.md
```

Run it against the already-published DLL as a second launch check. The CLI requires an absolute path for
`--executable`; a relative path is misread as a command:

```bash
macrodeck-plugin test \
  --executable "$(pwd)/src/HockeyLiveScores/bin/publish/linux-x64/HockeyLiveScores.dll" \
  --report markdown --output /tmp/hockey-live-scores-conformance-dll.md
```

## Installing the packaged artifact

Normal private installation is supported on Macro Deck 3.0.4 from the packed artifact. Signing is not
required for personal use, and the host's integrity verification must not be disabled or patched.

1. Open Macro Deck and go to **Plugins**.
2. Choose the local install action and select the downloaded
   `Sports-Scoreboard-0.1.0.macroDeckPlugin` (from the GitHub release or the repository's `release/`
   directory).
3. The host inspects the package and reports it as **unsigned** with an advisory warning.
4. Tick the unsigned-plugin confirmation and confirm. The host installs and activates it.

The host's confirmation dialog sends the package through its own installer with `allowUnsigned=true`.
The installer path behind that dialog was exercised on 3.0.4 on 2026-12-06: the install returned
`success: true`, `activated: true`, and only the expected `unsigned` advisory. Installing the same artifact again over the
existing version also succeeded, kept the saved configuration, and relaunched the plugin. The plugin
remains marked unverified; that is normal for an unsigned private build.

Unsigned is the only verdict that consent can admit. A malformed signature, a signature that does not
verify, a content mismatch, an untrusted root, or a revoked certificate is rejected and cannot be
overridden. Do not fabricate a signature, patch the host, edit its database, or disable integrity
verification.

### Development workflow (not an installation method)

`macrodeck-plugin run --project src/HockeyLiveScores` starts a self-registering development process and
pairs it through the desktop app with Developer Mode enabled. It is useful while editing the plugin, but
it bypasses the packaged installer and is **not** evidence that the artifact installs. Phase 4 used that
path; Phase 5 installed and ran the packed artifact itself.

### Linux RID and conformance finding

On this CachyOS host, `/etc/os-release` declares `ID=cachyos` and `ID_LIKE=arch`, so .NET 10 reports the
runtime identifier `arch-x64` (`dotnet --info` and `RuntimeInformation.RuntimeIdentifier`). The plugin
manifest keeps `linux-x64`, the portable Linux x64 target the real host launches, and (since Phase 13)
also declares `arch-x64`. The game data, polling, config flow and host integration all work from the
installed `linux-x64` entrypoint.

`macrodeck-plugin test --artifact` launches the packaged subject for the **current host RID** and does not
fall back from `arch-x64` to `linux-x64`. The exact failure is:

```text
error subject-launch-failed: The subject could not be launched: The manifest for
'com.example.hockey-live-scores' 0.1.0 declares no entrypoint for 'arch-x64' or its fallbacks.
```

CLI 3.1.0 exposes `--rid` only on `build`; `test` and `run` have no supported RID override. Phase 13
resolved this without disguising the OS or altering the `linux-x64` target: `manifest.json` declares both
`linux-x64` and `arch-x64`, and `macrodeck-build.json` stages the `arch-x64` entrypoint from the same
`dotnet publish -r linux-x64` output. Artifact conformance now passes for the host RID; see
[Phase 13 validation results](#phase-13-validation-results). Running the suite against the project or the
published framework-dependent DLL also continues to pass.

## Phase 2 NHL data layer

### Approved endpoints and verified fields

The original single-game paths use the first two endpoints; Phase 6 adds the explicit daily scoreboard
endpoint below.

| Endpoint | Purpose |
| --- | --- |
| `GET https://api-web.nhle.com/v1/gamecenter/{gameId}/landing` | Featured-game detail and live clock |
| `GET https://api-web.nhle.com/v1/club-schedule-season/{TEAM}/now` | Favorite-team schedule for the featured game |
| `GET https://api-web.nhle.com/v1/score/{YYYY-MM-DD}` | All games for one explicit local date, for the Sports Scoreboard widget |

Observed on 2026-12-05:

- The landing response provided `id`, `gameState`, `gameScheduleState`, `gameDate`, `startTimeUTC`,
  `gameType`, `season`, `periodDescriptor` (`number`, `periodType`, `maxRegulationPeriods`), `clock`
  (`timeRemaining`, `secondsRemaining`, `running`, `inIntermission`), and `homeTeam` / `awayTeam` with
  `id`, `abbrev`, `commonName.default`, `placeName.default`, `score`, and `sog`.
- The schedule response provided `currentSeason`, `previousSeason`, `clubTimezone`, and `games[]` with
  `id`, `gameDate`, `startTimeUTC`, `gameState`, `gameScheduleState`, `gameType`, `periodDescriptor`,
  `gameOutcome.lastPeriodType`, and the same team fields.
- The landing response does not expose `gameOutcome` or an end time. The two-hour final display
  therefore uses a caller-supplied `FinalObservation`, not a guessed end time.
- The current-season sample contained `FUT`, `LIVE`, `CRIT`, `FINAL`, and `OFF`. `PRE`, `PPD`, `CANC`,
  and `SUSP` are matched exactly from the NHL code list but were not present in that sample.

### Daily score endpoint (Phase 6)

`GET /v1/score/{YYYY-MM-DD}` was verified on 2026-12-06 with explicit dates. The live response contains a
top-level `games[]` whose entries reuse the schedule-game shape and add `clock` and `gameOutcome`.
`periodDescriptor`, scores, shots, team abbreviations, `startTimeUTC`, `gameState` and
`gameScheduleState` are present. The response also carries unrelated `oddsPartners`, broadcast and ticket
fields; the plugin ignores them and requests no logo, odds or betting data. Observed payloads were about
23 KiB for six games and 93 KiB for twelve games. The existing 2 MiB cap, 10-second timeout,
cancellation, User-Agent handling and fixed base address apply unchanged. The client never uses
`/score/now`.

No endpoint, credential, telemetry, undocumented dependency, hardcoded User-Agent, or polling loop was
added outside the dedicated scoreboard service. `NhlApiClient` fixes the HTTPS base address, validates
game IDs and team abbreviations before any request, sets a 10-second per-request timeout, caps the
response at 2 MiB, accepts a cancellation token, and parses JSON with `System.Text.Json`.

### Components

| Type | Responsibility |
| --- | --- |
| `NhlApiClient` / `INhlApiClient` | Fixed-address HTTP retrieval, size limit, timeout, cancellation, deserialization |
| `NhlGameLandingResponse` and models | Landing response shapes; every optional field is nullable |
| `NhlClubScheduleResponse` and models | Club schedule response shapes |
| `NhlGameStateMapper` | Exact game/schedule state mapping, including `Unknown` |
| `NhlIdentifiers` | Ten-digit game-id validation and current team-abbreviation normalization |
| `GameResolver` | Pure favorite-team and pinned-game selection; no HTTP |
| `GameResolutionContext` / `FinalObservation` | Explicit current time and caller-observed final timestamp |
| `ScoreFormatter` | Pure display formatting; missing data stays null |
| `ClockInterpolator` | Pure countdown interpolation and `MM:SS` formatting |
| `FormattedGame` | Display-ready fields, each optional when the response lacks it |
| `NhlApiException` | HTTP, malformed-JSON and size-limit failures |

### State mapping

The mapper uses the exact code and never guesses an unknown value into a normal state.

| NHL `gameState` | Internal state | Evidence |
| --- | --- | --- |
| `FUT` | `Scheduled` | Observed in current-season schedules |
| `PRE` | `PreGame` | Documented; not in Phase 2 sample |
| `LIVE` | `Live` | Observed, including intermission and stopped-clock states |
| `CRIT` | `Critical` | Observed late in regulation with a running clock |
| `FINAL` | `Final` | Observed |
| `OFF` | `Final` | Observed |
| `PPD` | `Postponed` | Documented; not in Phase 2 sample |
| `CANC` | `Canceled` | Documented; not in Phase 2 sample |
| `SUSP` | `Suspended` | Documented; not in Phase 2 sample |
| anything else / null | `Unknown` | Conservative fallback |

Schedule states map as `OK` → `Ok`, `PPD` → `Postponed`, `CANC` → `Canceled`, `SUSP` → `Suspended`, and
anything else → `Unknown`. When a game's `gameState` is recognized it wins; the schedule state is used
only to refine an otherwise unknown game. `Unknown` is a verified response with an unrecognised state,
not a failure, and it is never classified as live, final, postponed, or canceled.

### Resolution rules

Favorite-team mode:

1. If the team has a live or critical game, show it.
2. Otherwise, show a final game only when the caller's `FinalObservation` matches that game and is within
   the two-hour `GameResolutionContext.DefaultFinalDisplayWindow`.
3. Otherwise, show the earliest current-or-upcoming game, ordered by `startTimeUTC`. Postponed, canceled,
   suspended, and unknown games are returned as such rather than silently skipped in favour of a later
   game. A 24-hour lookback keeps a just-finished or just-postponed game visible while the API catches up.
4. If nothing qualifies, return `None` with a message.

Pinned-game mode resolves the supplied ten-digit ID directly from its landing response. An invalid ID,
a missing response, a response with no ID, or a response for a different ID is reported as a failure.
It never silently substitutes another game.

### Formatting rules

- Matchup: `Away Name at Home Name`.
- Scoreline: `AWAY x - y HOME`; shots: `Shots: AWAY x - y HOME`.
- Period: `1st`, `2nd`, `3rd`, `OT`, or `SO`; unknown descriptors stay null.
- Live clock: countdown interpolated from the last `secondsRemaining` plus the UTC observation time,
  only while `running` is true. Intermission shows `Intermission`, hides the clock and is flagged.
- Final status: `Final`, `Final (OT)`, or `Final (SO)`, using the landing period descriptor or the
  schedule's `gameOutcome.lastPeriodType`.
- Scheduled start: converted to the supplied local time zone and formatted
  `yyyy-MM-dd HH:mm zzz`.
- Missing scores, shots, clock, period or start time remain null; the formatter never invents a value.
- `LIVE` and `CRIT` are presented as `Live`; `Unknown` is presented as `Unknown`, not `Live` or `Final`.

## Phase 3 runtime

Phase 3 connects the Phase 2 data layer to the Macro Deck plugin lifecycle. It adds a single polling
coordinator, an immutable snapshot cache, adaptive scheduling, error backoff, idle pausing, minimal
persistence, Macro Deck variables, a featured-game state-provider action, and a manual refresh action.
During Phase 3 the production settings source returned "unconfigured"; the Phase 4 config flow now
supplies the favourite team or pinned game, and Phase 5 validated that path from the packaged artifact.

### Components

| Type | Responsibility |
| --- | --- |
| `HockeySnapshot` / `HockeySnapshotStore` | Immutable snapshot record and thread-safe, lock-free published cache (`Volatile.Read` / `Interlocked.Exchange`) |
| `HockeyPollingCoordinator` | Single-flight loop, adaptive interval, backoff, `Retry-After`, stale retention, idle pause, metadata persistence |
| `HockeyPollingPolicy` | Pure interval and backoff selection from state, age and failure count |
| `ActivityTracker` | State-provider cadence tracking; distinguishes active, idle, and never-observed |
| `HockeySettings` / `IHockeySettingsSource` | Normalized selection, configuration fingerprint, and the host-configuration boundary |
| `HockeyMetadata` / `HockeyMetadataStore` | Atomic temp-and-move metadata file; tolerates missing or corrupt files |
| `HockeyVariableCatalog` / `HockeyVariableReader` | Eager `hockey_*` variable catalog and cached reader that never performs HTTP |
| `FeaturedGameAction` | Ten static state-provider states; appearance controls colour and icon only |
| `RefreshScoresAction` / `RefreshActionSupport` | Manual refresh through the same coordinator with truthful results |
| `HostUserAgentHandler` | Adds the host-supplied `IHostHttp.UserAgent` to every request |

### Snapshot status

| Status | Meaning |
| --- | --- |
| `ok` | The most recent successful poll is current and verified |
| `stale` | A previous good snapshot is retained after a transient failure |
| `unavailable` | No usable data (initial failure, pinned mismatch, or no selection) |
| `unconfigured` | No team or game is configured; no request is made |

The last-known data is stored separately from the current verified status, so a stale snapshot keeps
its old score and start time while the status reports that a refresh failed. Missing values stay
unavailable and are never rendered as zero.

### Polling policy

| Condition | Interval |
| --- | --- |
| Live | 20 seconds |
| Intermission | 30 seconds |
| Starting within 60 minutes | 60 seconds |
| Starting within 6 hours | 5 minutes |
| Starting within 24 hours | 15 minutes |
| More than 24 hours away | 6 hours |
| Final within the 2-hour display window | 30 minutes |
| No game / offseason / final expired | 6 hours |

Error backoff is `30s → 60s → 2m → 5m → 15m`, with 15 minutes as the ceiling. A `Retry-After` header
raises the delay when it is longer than the configured backoff. Backoff resets after any success. When
a transient failure occurs after a good poll, the previous snapshot is kept and reported as `stale`.
Requests never run concurrently; a manual refresh joins an in-flight request instead of duplicating it,
and repeated manual refreshes inside the minimum spacing return the cached snapshot.

### Activity

The coordinator never treats a variable read as an activity signal. Activity comes only from the
state-provider cadence: two reads within 10 seconds mean active, roughly every 2 seconds while the
deck is open and roughly every 30 seconds as an idle heartbeat. After 10 minutes without active
cadence, network polling stops; the next confirmed active cadence wakes the loop and refreshes
immediately. A single read after a long gap is not treated as proof of activity on its own, and if no
cadence has ever been observed the plugin does not assume idle. This prevents a frozen or sleeping host
from polling indefinitely while still waking correctly.

### Persistence

Only four values are persisted, in the host data directory from
`MACRO_DECK_PLUGIN_DATA_DIRECTORY` (falling back to the configured data directory):

- the configuration fingerprint,
- the featured game ID,
- the first-seen final timestamp,
- the last successful refresh timestamp.

Writes go to a temporary file and are moved into place atomically. Missing, unreadable or corrupt
metadata is treated as empty. Writes are throttled, and structural changes such as a new final
observation are flushed promptly. Persisting the first-seen final timestamp is what lets a final game
survive a restart for its two-hour display window.

### Variables

The integration publishes 20 eager `hockey_` variables for matchup, scores, shots, period, clock,
state, status and a combined status line. They are read from the cached snapshot only, with no HTTP on a
variable read or on `GetActionStateAsync`, and missing values report unavailable. Start time is formatted
for the host locale. The catalog is bounded deliberately; no Phase 0 variable list existed, so it is
derived from the Phase 2 `FormattedGame`, the resolved state, and team data.

### Featured game states

`FeaturedGameAction` declares ten static states — `unconfigured`, `scheduled`, `live`, `intermission`,
`final`, `postponed`, `canceled`, `no-game`, `unavailable`, and `unknown`. The appearance controls only
colour and icon; labels never contain dynamic score text. `RefreshScoresAction` uses the same
coordinator and returns a truthful success or failure, including `NotConfigured` when no team or game
is set.

### Unconfigured behavior

When no configuration entry exists (or the entry is invalid), the production settings source returns
`unconfigured` and the plugin performs no NHL request. All integration tests use scripted clients and
test settings instead of live API calls.

## Configuration

Phase 4 added one optional configuration entry using the official Macro Deck config-flow API; Phase 5
validated it from the packaged artifact. It is not a
custom widget, does not use an external configuration server, and performs no network validation while
the flow is open. The entry stores no credentials or secrets.

### Entry and lifecycle

| Property | Value |
| --- | --- |
| Configuration required | No (`RequiresConfiguration = false`) |
| Multiple configurations | No (`AllowsMultipleConfigurations = false`) |
| Entries per plugin | One optional entry |
| Stored keys | `config_version`, `mode`, `team`, `game_id` |
| Current version | `1` |
| Default mode | Favorite team |
| Entry title | `Sports Scoreboard` (localized resource) |

Add or change the entry from the Sports Scoreboard integration in Macro Deck. The flow has one step,
**Choose the featured game**, with a selection mode and only the field for the chosen mode:

- **Favorite team** shows the 32 current NHL teams by readable English name and stores the official
  three-letter abbreviation. No logo or external image is loaded.
- **Specific game** shows a text field for the ten-digit NHL game ID. The value must match exactly ten
  digits before the flow completes.

Saving the flow writes the entry and the host reinitializes the integration so the new selection takes
effect immediately. Removing the entry reinitializes the integration with no selection. The entry
survives a host or plugin restart. Saving one mode clears the inactive mode's value, so a later run cannot
fall back to a stale team or game.

### Finding a game ID

Open the game on NHL.com and read the ten-digit number in the page address, for example `2026020471`.
The plugin accepts only the ten-digit format; it does not search by team, date, or opponent, and it never
guesses a nearby game.

### Invalid and missing configuration

The plugin treats all of these as `unconfigured` and makes no NHL request:

- no entry at all;
- an empty or missing value;
- a missing, unknown, or unsupported mode;
- a missing or unrecognized team abbreviation;
- a missing or malformed game ID;
- an unknown `config_version`;
- unreadable or corrupt persisted settings.

Each case produces a localized error in the flow where a value can be corrected, or a localized
`unconfigured` state when the stored data is read. It never substitutes another team or game. The saved
entry is not overwritten by a failed validation.

### Button setup

Use the integration variables directly as Macro Deck label text. The recommended two-line layout is:

| Line | Text | Example |
| --- | --- | --- |
| Primary | `{{ vars.hockey_scoreline }}` | `FLA 2 - 3 TOR` |
| Secondary | `{{ vars.hockey_status_line }}` | `Live 2nd 10:00`, `Final`, `Scheduled` |
| Alternative secondary | `{{ vars.hockey_matchup }}` | `Florida Panthers at Toronto Maple Leafs` |

`hockey_status_line` combines the game status with the period and clock while a game is live, and stays
short (`Final`, `Final (OT)`, `Scheduled`, `Pregame`, `Intermission`, `Postponed`, `Canceled`,
`Suspended`, `Unknown`) otherwise. Use `hockey_matchup` when the button should identify the teams
instead.

Before a game starts, or when a response lacks a score, the score variables are **unavailable** rather
than zero. Macro Deck renders an unavailable reference as `n/v`, so `{{ vars.hockey_scoreline }}` shows
`n/v` for a scheduled game. Keep `hockey_matchup` and `hockey_status_line` as the always-readable lines,
or use the host's availability state in a conditional label:

```text
{% if vars.hockey_scoreline.state.is_available %}{{ vars.hockey_scoreline }}{% else %}{{ vars.hockey_matchup }}{% endif %}
``` Other available variables include `hockey_status`, `hockey_period`, `hockey_clock`,
`hockey_start_time`, `hockey_shots`, `hockey_away_score`, `hockey_home_score`, `hockey_away_shots`,
`hockey_home_shots`, `hockey_away_team`, `hockey_home_team`, `hockey_is_live`, `hockey_is_intermission`,
`hockey_game_id`, `hockey_detail`, `hockey_state`, and `hockey_data_status`.

Variable text updates from the cached snapshot. Reading a variable never performs an NHL request.

### Featured Game state provider

Add the **Featured Game** action to a button when the button should change appearance with the game
state. The action declares ten static states: `unconfigured`, `scheduled`, `live`, `intermission`,
`final`, `postponed`, `canceled`, `no-game`, `unavailable`, and `unknown`.

- The state labels are static and localized; they never contain a dynamic score. Put
  `{{ vars.hockey_scoreline }}` (or another variable) in the button label for dynamic text.
- The state controls colour and icon only. Configure the appearance for each state in the action
  settings.
- Pressing the Featured Game button also requests a coordinated refresh. Add the separate
  **Refresh Scores** action to a different button if a dedicated refresh control is preferred.
- `Refresh Scores` returns a truthful result, including `NotConfigured` when no team or game is
  configured.

### State colours and icons

The default appearance uses a distinct background colour per state and white label text. The exact
colours are defined by `RefreshActionSupport.StateColor`; override them per state in the action editor if
needed.

| State | Default colour | Suggested meaning |
| --- | --- | --- |
| `live` | Green (`#2f855a`) | Game in progress |
| `intermission` | Teal (`#2c7a7b`) | Intermission |
| `scheduled` | Blue (`#2b6cb0`) | Upcoming game |
| `final` | Grey (`#4a5568`) | Game finished |
| `postponed` | Amber (`#b7791f`) | Postponed |
| `canceled` | Red (`#c53030`) | Canceled |
| `no-game`, `unavailable`, `unconfigured` | Grey (`#4a5568`) | Nothing to show |
| `unknown` | Purple (`#6b46c1`) | Unrecognised state |

Suspended games have no separate state-provider label; they are reported conservatively as `unknown`,
not as live, final, or canceled. The plugin ships no external images; use Macro Deck's built-in icon set
or your own icon pack.

## Sports Scoreboard widget (Phase 6)

The plugin registers one custom widget type, **Sports Scoreboard**, with the qualified id
`com.example.hockey-live-scores::scoreboard`. It appears in Macro Deck's widget picker beside the
built-in widgets and can be added, configured, resized, exported and imported like a built-in tile.

### What it shows

Each row shows the away abbreviation, away score, home abbreviation, home score and a status line:

- **Live:** `Live 2nd 10:00`, with the period and interpolated clock.
- **Intermission:** `Intermission`.
- **Scheduled:** `Scheduled · 7:30 PM` (the explicit start time in the host locale).
- **Final:** `Final`, `Final (OT)` or `Final (SO)`.
- **Postponed / canceled / suspended / unknown:** their conservative status, never guessed into live
  or final.

Missing scores render as `–` because the widget never invents a score. The design uses a dark navy
background, high-contrast off-white text, muted secondary text and green/blue/amber status accents. It
uses no NHL logos, team logos, external images or trademarked artwork.

### Configuration

Each widget stores its own configuration document. Phase 8 replaced the old single-team field with team
scope and multi-team selection plus game-state, information and presentation controls. Legacy
`{"team":"all"}` and `{"team":"MTL"}` documents are still migrated automatically. See
[Per-widget scoreboard configuration](#per-widget-scoreboard-configuration-phase-8).

The widget never reads the plugin-global featured-team configuration, so changing the Featured Game
entry does not change existing widgets. The JSON editor remains available as Macro Deck's normal
fallback.

### Responsive layout

The tile is a single root `UiResponsive`:

- A 1x1 tile is the default compact layout with the most important game.
- A tile at least 2 cells wide shows up to three rows.
- A tile at least 4 cells wide shows up to six rows in Automatic, five in Compact and eight in Detailed.
- A 1x2 tile shows the taller three-row layout.

Rows are marked with `overflow: shrink` so a small tile never paints rows outside its box. The official
`ui.list` component is deliberately **not** used on a deck tile: its documentation says lists belong to
dialog surfaces because a deck tile has its own gestures and a fixed box. The large layout therefore
shows more rows rather than an embedded scroll area.

The picker preview uses a three-game synthetic sample (live, scheduled and final) and performs no HTTP.
The editor preview reads the shared live state; a normal widget session holds a lease on the shared
service.

### Shared polling and caching

`HockeyScoreboardService` is a singleton. It owns:

- one `UiState<HockeyScoreboardSnapshot>` shared by every widget view;
- one cached daily scoreboard and one `GET /v1/score/{date}` request at a time;
- one polling loop, started by the first active widget/preview lease and stopped when the last lease is
  released;
- the existing 20-second live minimum spacing, adaptive intervals, cancellation and
  `30s → 60s → 2m → 5m → 15m` error backoff;
- an explicit local date, refetched when the local date changes (including a wake-up at local midnight);
- stale retention after a transient failure and recovery on the next successful poll.

No renderer, configuration surface, variable read or state-provider read performs HTTP. Multiple
widgets never trigger duplicate requests, and a team filter is applied to the cached rows. The existing
single-game coordinator, Featured Game action, Refresh Scores action and `hockey_*` variables are
unchanged and independent.

### Using it

1. Install the artifact using the normal unsigned local-install confirmation.
2. Open the deck editor and add **Sports Scoreboard** from the widget picker.
3. Configure **Show games for** as All games or one team.
4. Resize the tile; the responsive layout changes immediately.
5. Add more instances with different team filters if desired.

## Sports Center modal (Phase 7)

Short-pressing a Sports Scoreboard tile opens a native Macro Deck dialog called **Sports Center**. It is a
dialog surface, not a browser page, local server or separate application.

### Verified native API path

The implementation uses only the pinned Macro Deck 3.1.0 contracts:

- `WidgetTypeDescriptor.DefaultShortPressAction = new WidgetDefaultAction(SportsCenterAction.ActionId)`
- `ActionExecutionContext.OwnerWidgetId`, `OriginClientId`, `Ui` and `CancellationToken`
- `IUiInteractions.ShowModalAsync(string? originClientId, ModalDefinition, CancellationToken)`
- `ModalDefinition { ViewId, Title, Data }`
- `UiSurfaceKinds.Dialog` with `UiSessionModes.Exclusive`
- `UiDialogSurfaceAttributes.ViewId`, `Data`, `Culture` and `HourCycle`
- `IUiProvider.CreateSessionAsync`
- `IUiSession` / `UiView` / `ViewSession`-style session wrapper
- `IWidgetApi.GetWidgetDataAsync` to read the originating widget’s team
- `Answer = UiValue.Of("close")` on the close button for the native modal completion path

`SportsCenterAction` is the widget’s default short-press action. It reads the owner widget’s stored
`team` through `IWidgetApi`, then calls `ShowModalAsync` with:

```json
{
  "widgetId": "<originating widget id>",
  "team": "all"
}
```

The dialog provider reads those values from the dialog surface data. It never writes widget data, so a
temporary team selection inside the modal cannot change the saved widget configuration.

### Modal interface

- Header with **Sports Center**, selected sport/team summary, live count and stale indicator.
- Native close button plus the client’s own modal dismissal.
- Sport selector foundation with only **NHL** present; no fake NBA/MLB/NFL/soccer entries.
- Team selector with All games and all 32 NHL clubs, using the existing team catalog.
- Scrollable game list with full team names, scores, live period/clock, intermission, scheduled start,
  final status and OT/SO information.
- Loading, empty, stale and unavailable states.
- Narrow dialog layout uses a horizontal team strip; wider dialogs use a team sidebar and a larger game
  panel through `UiResponsive`.
- The modal uses `ui.list` because it is a dialog surface, unlike the deck tile.

The selected team is local dialog state. The shared `UiState<HockeyScoreboardSnapshot>` drives all game
updates, so multiple dialogs and widgets see the same cached daily data without additional HTTP requests.

### Tests

`SportsCenterTests` covers the default short press, modal data and origin client, All/team initial
selection, team-filter changes, shared-state updates, two independent modal sessions, empty/loading/
stale/error states, close-button answer semantics and lease release. Dialog layouts are rendered through
the official `UiTestHost`.

## Per-widget scoreboard configuration (Phase 8)

The scoreboard uses one validated configuration document per widget instance. The default is NHL; an NBA widget selects `"sport": "nba"` and NBA team codes. The default configuration is:

```json
{
  "sport": "nhl",
  "teamScope": "all",
  "teams": [],
  "showLive": true,
  "showScheduled": true,
  "showFinal": true,
  "teamDisplay": "abbreviation",
  "showScores": true,
  "showStatus": true,
  "showPeriodClock": true,
  "showStartTime": true,
  "showFinalDetail": true,
  "displayMode": "auto"
}
```

### Backward-compatible migration

`HockeyScoreboardConfiguration.Parse` accepts the old Phase 6/7 documents:

- `{"team":"all"}` → All games with all defaults.
- `{"team":"MTL"}` → Selected teams `["MTL"]` with all defaults.
- An invalid legacy team code → safely falls back to All games.
- Missing properties → safe defaults.
- Wrong-typed properties and malformed values → defaults rather than a crash.
- New selected-team lists drop invalid codes, normalize case and remove duplicates.
- Selected teams with an empty list intentionally produce no games and an explicit empty state.

The config UI writes the new keys. The old `team` key remains readable and is preserved if an older
profile still carries it; new behavior is driven by `teamScope` and `teams`.

### Team selection and game filters

- **All games** uses the full daily snapshot.
- **Selected teams** uses the SDK's `UiMultiSelectInput` with the existing 32-team catalog.
- A game is shown once even when two selected teams play each other.
- **Show live games**, **Show scheduled games** and **Show final games** are independent
  `UiBooleanInput` toggles.
- Disabling all state filters never silently shows games: the tile displays `No game states selected.`
- Postponed/canceled/suspended/unknown rows appear only in the unfiltered default; narrowing to
  live/scheduled/final does not invent another category for them.

### Information visibility

Independent controls select:

- team abbreviations or full names;
- scores;
- base status;
- period and live clock;
- scheduled start time;
- final OT/SO indication.

When scores are hidden, the score nodes are omitted. When all status-related options are hidden, the row
keeps the team information but no status line. The modal always renders the expanded detail.

### Presentation modes

- **Automatic** keeps the original responsive row capacities.
- **Compact** prioritizes scores and the base status; period, clock and start time are omitted from the
  tile status line while final OT/SO remains visible when enabled.
- **Detailed** uses all enabled information and a larger row capacity on large tiles.

Small tiles still show one row, medium/tall layouts show three or four, and large layouts show up to
eight rows. The responsive layouts, safe-area padding and `overflow: shrink` behavior remain in place,
so a tile degrades by limiting rows and secondary information rather than overflowing.

### Sports Center integration

The modal now receives the widget's full configuration as dialog data. Its local configuration starts
with the widget's team scope, selected teams and state filters. The team chips are toggleable and the
Live / Scheduled / Final state chips filter the expanded game list. These changes are local to that
dialog session and are never written back to the widget.

The modal continues to consume the single `HockeyScoreboardService` snapshot. No filtering or display
change sends an HTTP request.

## Multi-sport foundation and NBA (Phase 9)

### Provider decision

NBA uses ESPN's public scoreboard endpoint:

```text
GET https://site.api.espn.com/apis/site/v2/sports/basketball/nba/scoreboard?dates=YYYYMMDD
```

This is **not an official NBA API and is not documented or supported by ESPN as a public API contract**.
It requires no credentials and was verified in the current environment, returning seven games and a
30-team catalog for 2026-12-06. It is isolated behind `NbaApiClient`/`NbaScoreboardService`; the rest of
the plugin never sees ESPN response objects. ESPN/Disney terms restrict automated scraping and
commercial use, and the endpoint can change, rate-limit or disappear without notice. This implementation
is for the project's personal, non-commercial local use; it is not claimed as an official or supported
ESPN integration. No real response bodies are committed as tests; tests use hand-written synthetic
fixtures.

### Shared contracts

The shared layer is intentionally small:

- `SportsIds` — stable `nhl`, `nba`, `mlb` and `soccer` ids.
- `SportTeam` — provider-specific team abbreviation + readable name + optional Soccer short name.
- `SportGame` — sport-neutral row with teams, scores, status, period/quarter, clock, start time, final
  detail, flags and optional typed sport details (`BaseballSituation`, `SoccerMatchDetails`).
- `SportsScoreboardSnapshot` — date, status, rows, competition/season identity and local filtering.
- `ISportsScoreboardService` — one provider-owned state, start/stop and lease contract.
- `ISoccerScoreboardService` — adds competition/season catalogs, scoped teams, per-competition state and
  scoped leases.
- `SportsRegistry` — resolves implemented providers; unknown sports fall back to NHL.
- `SportsCatalog` — the one authoritative static team catalog accessor for NHL, NBA and MLB. Soccer
  teams are competition-scoped and resolved through the Soccer provider.

NHL keeps its existing `HockeyScoreboardService`, `HockeyPollingCoordinator`, `ScoreFormatter` and original
snapshot. The service now also publishes a mapped `SportsState` for the shared widget. Existing NHL
variables, Featured Game action, Refresh Scores and config-flow behavior are unchanged.

### NBA provider

`NbaScoreboardService` owns one shared NBA snapshot and one polling loop. It uses:

- explicit `dates=YYYYMMDD` requests based on the local date in `America/Toronto`;
- ESPN's `events[].competitions[].competitors` home/away scores;
- `status.type.state`, `description`, `detail`, `period` and `displayClock`;
- quarter labels `Q1`–`Q4`, plus `OT`, `2OT`;
- `Halftime` without inventing a clock;
- `Final` and `OT` final detail;
- postponed/canceled/suspended/unknown safely as non-live, non-scheduled, non-final rows;
- the same single-flight, 20-second minimum spacing, adaptive intervals, backoff, stale retention,
  local-midnight refresh and lease-driven lifecycle as NHL.

The NBA team catalog contains the 30 current ESPN abbreviations, including `GS`, `NO`, `NY`, `SA` and
`UTAH`. It is used by the provider, widget configuration and Sports Center; there is no duplicate list.

### Widget selection

The existing widget type remains `com.example.hockey-live-scores::scoreboard`. Its configuration now
includes:

- `sport`: `nhl` (default), `nba`, `mlb` or `soccer`;
- Soccer `competition` and `season` plus competition-scoped provider team ids;
- the existing team scope, multi-team selection, state filters, visibility controls and display modes.

The config UI uses a sport choice and a dynamic team multi-select from the selected sport's catalog.
Changing sport clears the old team selection so NHL codes cannot leak into an NBA widget. Legacy
configurations without `sport` remain NHL.

The tile renders the provider's sport-neutral rows, so an NBA widget shows quarter/game-clock labels and
NBA team names without being forced into hockey period fields. The same responsive, compact/detailed and
visibility settings apply.

### Sports Center

The modal receives the widget's sport along with its teams and state filters. Its sport selector lists
only the providers in the registry; temporary sport/team/state changes remain local to
that dialog and never write the widget configuration. Switching sports resets the temporary team filter
to All games and reads the newly selected provider's shared state. No second polling service or cache is
created.

## MLB integration (Phase 10)

### Source decision

MLB uses the MLB Stats API:

```text
GET https://statsapi.mlb.com/api/v1/schedule?sportId=1&date=YYYY-MM-DD&hydrate=team,linescore
```

It is MLB's public Stats API and requires no key or paid subscription. The response carries MLB
copyright/terms; no SLA or stable public contract is assumed, and the client is isolated in the MLB
provider. No other MLB endpoint is called.

Verification on 2026-12-06:

- Current date (offseason): HTTP 200, empty `dates` array. This is expected, not a provider failure.
- 2026-07-01: HTTP 200, 14 games with team scores, status, `linescore` and final/extra-inning detail.
- Team catalog: HTTP 200, 30 teams with abbreviations and names.

The `linescore` exposes `currentInning`, `currentInningOrdinal`, `inningState`/`inningHalf`, `isTopInning`,
`outs`, `balls`, `strikes`, `scheduledInnings`, linescores and optional `offense.first/second/third`
runner objects. Runner/count data is modeled only when supplied; it is omitted when absent. Live-game
situation fields were not observable during the offseason, so the normal suite uses hand-written
synthetic payloads for those cases.

### MLB model and provider

- `MlbTeamCatalog` contains the 30 MLB Stats abbreviations and names, including `CWS`, `KC`, `SD`, `SF`,
  `TB`, `WSH` and `ATH`.
- `MlbApiClient` uses the fixed Stats API base, explicit date, 10-second timeout, 2 MiB cap,
  cancellation and the host User-Agent.
- `MlbScoreboardService` owns one shared MLB state/cache and one polling loop. It uses the same lease,
  single-flight, adaptive interval, backoff, stale retention and local-midnight behavior as the other
  providers.
- `BaseballSituation` is a strongly typed optional field on `SportGame` carrying inning, half, outs,
  balls, strikes and first/second/third occupancy. NHL and NBA leave it null.
- MLB presentation remains in the MLB provider: inning/half labels (`Top 5th`, `Bottom 9th`), count,
  outs, base runners, `Final/10` extra-inning detail and scheduled local start times. The generic widget
  receives display strings and optional typed baseball details, not hockey/NBA assumptions.

### Widget and Sports Center

The existing widget type and configuration gain `sport: "mlb"`. The sport-aware team multi-select
switches to the 30 MLB teams; changing sports clears the old team selection. MLB tiles use the same
visibility controls: inning/situation information is the MLB interpretation of the period/clock toggle,
scores and status can be hidden, and Automatic/Compact/Detailed modes apply.

The Sports Center registry now contains NHL, NBA, MLB and Soccer (Soccer added in Phase 12). Opening from
an MLB or Soccer widget selects that sport and the saved scope; temporary sport/team/state changes
remain local to the modal and use each provider's shared state. No separate cache or modal polling loop
exists.

## Soccer integration (Phase 12)

### Source decision

Soccer uses OpenLigaDB:

```text
GET https://api.openligadb.de/getavailableleagues/{season}
GET https://api.openligadb.de/getavailableteams/{shortcut}/{season}
GET https://api.openligadb.de/getmatchdata/{shortcut}/{season}
GET https://api.openligadb.de/getmatchdata/{shortcut}/{season}/{groupOrderId}
GET https://api.openligadb.de/getlastchangedate/{shortcut}/{season}/{groupOrderId}
```

No registration, API key or paid subscription is required. The data is licensed under ODbL 1.0.
Attribution: `Data from OpenLigaDB (www.openligadb.de), licensed under ODbL 1.0`. OpenLigaDB is a
community-maintained project with no SLA. Its terms explicitly allow hobby and specialist applications
and ask for last-change polling, a 30–60 second live interval per league, jitter, caching and backoff.
The response contains no club logos in the plugin UI; `TeamIconUrl` is deliberately not modelled.

Verified on 2026-12-06:

- `getavailableleagues/2026` returned 89 entries. The supported families resolved to `pl`, `bl1`, `bl2`,
  `bl3`, `dfb`, `ucl`, `uel` (shortcut `uel2026`), `uecl` (shortcut `uecl2026`) and `ere`.
- Team catalogs returned 18–36 teams per competition (20 for the Premier League).
- Season match data returned 306–380 matches for league seasons, 56 for DFB-Pokal and 144 for the
  Champions League.
- The current-day Premier League query returned 3 fixtures. They had no structured results at probe
  time, so the provider honestly reported `Awaiting update`, not `LIVE`.
- La Liga, Serie A and Ligue 1 were not present in the current OpenLigaDB catalog. They are not offered
  rather than being shown as empty or invented competitions.

### Competition, season and team model

Soccer is competition-first: a widget selects a stable competition id (`pl`, `bl1`, …), a season, and
then all teams or provider team ids from that competition's catalog. `SportCompetition` keeps the stable
id, friendly name, region, provider, actual season shortcut and capabilities. The provider resolves the
live shortcut from the catalog (for example `uel` → `uel2026`). Team ids are competition-scoped; the same
club can have different ids in different competitions. `ISoccerScoreboardService` exposes
`Competitions`, `TeamsFor`, `StateFor`, `Acquire(competition, season)` and catalog error state.

### Results and live-state honesty

The provider selects scores by `matchResults[].resultTypeKind` (`HalfTime`, `After90Minutes`,
`AfterExtraTime`, `AfterPenalties`), not by array position. The main score uses the latest non-penalty
stage; a shootout is shown separately as `pens 3–5`. Missing results remain null. Goals are shown with
their verified minute when present; the last goal minute is never treated as the current clock.

OpenLigaDB has no explicit live flag or match clock. An unfinished match whose kickoff has passed is
reported as `In progress` when there is half-time or goal evidence, and `Awaiting update` when there is
none. The plugin never labels a match `LIVE` merely because its kickoff time has passed.

### Caching, polling and fair use

- One shared Soccer service for all widgets; one snapshot per competition/season.
- Competition and team catalogs are cached for six hours and retain the last good list on failure.
- The season schedule is loaded once per competition per local day; group-level
  `getlastchangedate` polling only fetches a group when its change token differs.
- Live/unconfirmed matches: 45 seconds plus deterministic per-league jitter. Scheduled matches: 2 minutes
  inside one hour, 15 minutes otherwise. No matches today: next local midnight. Errors: exponential
  backoff with `Retry-After` honoured and capped at one hour.
- Requests are shared across widgets and the modal; there is no per-widget or per-team polling.

### Widget and Sports Center

The existing widget type gains `sport: "soccer"` plus `competition` and `season`. The sport choice lists
NHL, NBA, MLB and Soccer. The team multi-select switches to the selected competition's teams and clears
on sport/competition/season changes. The tile uses provider short/full team names, shows a phase only
when supplied, and keeps the existing responsive, visibility and display-mode controls.

The Sports Center shows competition chips, scoped teams, matchday, HT/FT/AET/pens stage details and
goals, plus the ODbL attribution. Temporary competition/team changes never write widget configuration;
the modal swaps only the soccer competition lease it is displaying.

## Phase 5 hardening

The Phase 5 review covered refresh races, cancellation and shutdown, persistence corruption, game-state
transitions, time-zone and date rollover, request volume, file writes, network destinations, log content
and missing error handling.

- The single-flight gate still prevents a manual refresh from overlapping a scheduled request. A manual
  press inside the 20-second minimum spacing returns the cached snapshot.
- Shutdown cancels the loop and any in-flight request, then waits for the flight before returning. On the
  real host the plugin exited 26–30 ms after the stop request.
- Metadata writes remain atomic, serialized and throttled; a corrupt or missing file becomes empty
  metadata instead of a failure.
- The fixed NHL base address, 2 MiB cap, 10-second deadline and host-supplied User-Agent are unchanged.
  No new endpoint, dependency, background service or network destination was added.
- Logs contain status, paths and exception messages but no credentials, tokens or response bodies.
- The only correctness gap found was diagnostic: a stored-configuration problem was logged as a bare
  enum even though localized messages already existed. Logging now resolves the localized template,
  falling back to `en` for a host culture such as `en-CA`, and a regression test covers both cultures.

Synthetic fixtures cover network failure, stale retention, recovery, idle-to-active wake-up, concurrent
manual/scheduled refresh, cancellation, restart persistence and corrupt metadata. The live host checks
cover the states that need a real host: installation, config lifecycle, state-provider registration,
action execution, template rendering and clean shutdown.

## Phase 12 validation results

Recorded on 2026-12-06 with .NET SDK `10.0.114` and plugin CLI `3.1.0`. Phase 12 did **not** install the
artifact into the active Macro Deck profile or modify its database. Tests use hand-written synthetic
fixtures and the official UI test host; no live NHL, NBA, MLB or OpenLigaDB request is made by the normal
suite.

| Check | Result |
| --- | --- |
| Release build | Passed, 0 warnings, 0 errors |
| Warnings-as-errors build | Passed, 0 warnings, 0 errors |
| Full test suite | 379 total, 378 passed, 1 skipped, 0 failed |
| Skipped test | Optional live NHL smoke test, `Skip` by default, never run automatically |
| Vulnerable packages | None reported for either project |
| Deprecated packages | None reported for either project |
| Floating versions | None |
| Development manifest validation | Passed, 0 errors, 0 warnings |
| Publication manifest validation | 2 expected errors: `publisher` and `repository` are missing |
| Artifact validation | Passed at package level, 0 errors, 2 publication warnings |
| Artifact inspection | Passed; `linux-x64`, framework-dependent `dotnet 10.0`, 17 entries, unsigned |
| Project conformance | Passed; 34 passed, 0 failed, 16 skipped |
| Published-DLL conformance | Passed; 35 passed, 0 failed, 15 skipped |
| Artifact conformance | Blocked by host RID `arch-x64`; resolved in Phase 13 with a dual-RID artifact |
| Active-profile install | Not performed in Phase 12, per the strict boundary |
| OpenLigaDB access | Verified without credentials; HTTP 200 for leagues, teams, season/group matches and change timestamps |
| Soccer competition catalog | Verified 9 supported families with the actual 2026 shortcuts, including `uel2026` and `uecl2026` |
| Soccer team catalogs | Verified 18–36 teams per competition with provider team ids and short names |
| Soccer current day | Verified 3 Premier League fixtures on 2026-12-06; unfinished/no-result matches reported as `Awaiting update`, never `LIVE` |
| Soccer result stages | Verified HalfTime, After90Minutes, AfterExtraTime and AfterPenalties structures; modeled `pens 3–5` separately |
| Soccer caching | Passed; shared competition request, separate competition snapshots, last-change group refresh, stale retention and recovery |
| Soccer fair use | Passed; 45-second live spacing with jitter, cheap change polling, midnight idle poll, exponential backoff and `Retry-After` |
| Soccer widget | Passed; short/full names, in-progress/awaiting states, HT/FT/AET/pens and missing-clock safety |
| Sports Center | Passed; four-sport selector, Soccer initial competition/season, scoped team switching, ODbL attribution and scoped leases |
| NHL/NBA/MLB compatibility | Passed; all prior Phase 1–10 tests remain green |

Note: the recommended `MDC0504` cancellation-reply check was skipped by the project run and passed in the
published-DLL run. Every required conformance check passed in both runs, and there were no failures.

The final artifact SHA-256 is:

```text
8dd64d8260533a56a915da7d9cbcdb54e1d560a7d1bf300f095f12a6890aadfb
```

`artifacts/com.example.hockey-live-scores-0.1.0-linux-x64.macroDeckPlugin`, 1,271,886 bytes, 17 entries
(3,473,037 bytes uncompressed).

Phase 5–10 installation, dialog, config lifecycle, real-host polling, state-provider and clean-shutdown
checks remain the baseline; Phase 12 adds the OpenLigaDB competition-aware provider and Soccer
presentation.

## Game Center (detailed scoring events)

Every Sports Center game row is selectable. Selecting a game opens **Game Center** inside the same
dialog; **Back to games** returns to the sport/competition/team/state filters. The view is built only
from provider data: it never invents a player, assist, event or statistic.

### What is shown

| Sport | Scoring timeline | Additional details |
| --- | --- | --- |
| NHL | scorer, up to two assists, period, exact time, score after the goal, power-play/short-handed/overtime/empty-net indicator, and penalties with the penalised player, drawn-by player and duration | live clock and the complete final timeline |
| NBA | scorer, assisting player when the play text identifies one, quarter, clock, 2/3/free-throw points and score after the play | team totals and the top five players per team with PTS/REB/AST/STL/BLK from ESPN's box score |
| MLB | batter at the plate, RBI, pitcher, inning, outs, runner(s) who scored, play description, home run/scoring-play type and score after the play | linescore R/H/E and W/L/S decisions. Baseball has no hockey-style assists, so none are shown |
| Soccer | scorer, match minute, penalty/own-goal/extra-time flag and score after the goal | match result stages. OpenLigaDB does not provide assists, cards or substitutions for these matches, so those are marked unavailable rather than invented |

- The timeline is chronological. The newest scoring event is marked **LATEST** during live games, and
  events that arrive after the first snapshot are marked **NEW**.
- Events are deduplicated by provider id and ordered by the provider's sequence, period, at-bat or
  match minute.
- The complete history is available in pages of 8 events with **Older**, **Newer** and **Latest**
  controls. Paging keeps long NBA and historical timelines within the host's UI message limit.
- Live refresh runs every 15 seconds for NHL/NBA/MLB and every 20 seconds for Soccer while Game Center
  is open. A failed refresh keeps the last confirmed timeline and marks it stale.
- No licensed player or team artwork is available, so the UI does not display player images, club
  crests or team logos.

### Validation

Recorded on 2026-12-07 with .NET SDK `10.0.114` and plugin CLI `3.1.0`. The feature was exercised in
the **isolated** Macro Deck 3.0.4 host, not in the active profile.

| Check | Result |
| --- | --- |
| Release build | PASS; 0 warnings, 0 errors |
| Warnings-as-errors build | PASS; 0 warnings, 0 errors |
| Full test suite | PASS; 389 total, 388 passed, 1 skipped, 0 failed |
| Artifact validation | PASS; 0 errors, 2 publication warnings |
| Artifact conformance | PASS; 38 passed, 0 failed, 12 skipped |
| Project conformance | PASS; 34 passed, 0 failed, 16 skipped |
| NHL Game Center (live) | PASS; scorer, assists, period/time, score, penalties, LATEST, and the clock advanced 07:00 → 06:32 without reopening |
| NBA Game Center (live) | PASS; 2/3/free-throw plays, scorer, assists, quarter/clock, score, team totals and top-five player stat lines; paging moved 108–115 → 100–107 |
| Soccer Game Center | PASS; the match opened, showed the awaiting-update state and the OpenLigaDB limitation notes; today's Premier League fixtures had no event data |
| MLB Game Center | Fixture-tested; the current date is the offseason and the provider has no game to open |
| Responsive layouts | PASS; narrow and wide trees render in the UI test host, and the live client used the narrow modal |
| Licensed artwork | PASS; none is used |

The current validated development artifact (Phase 18.1) is:

```text
artifacts/Sports-Scoreboard-0.1.0.macroDeckPlugin
2,639,845 bytes, 32 entries, 7,218,354 bytes uncompressed
SHA-256 3334f2626b71e91a048374287dadafe34cbd16a4ff60abe99d118aba66064682
```

Both entrypoints contain the identical `HockeyLiveScores.dll` (SHA-256
`cd30964558ce12af70b842b2cd6ab56040b55a9b7c388f9a0fd3e979153cd016`).
Artifact conformance is 38 passed, 0 failed, 12 skipped; project conformance is 35 passed, 0 failed,
15 skipped. The complete suite is 397 total, 396 passed, 1 skipped.

**Phase 18 is the active production version.** 2,637,030 bytes, SHA-256
`cb5c85cc85539a0cb89b81bb7faac3171c923f91b0015acd4ea8077db724d0f4`, DLL
`3a19a4608636c404457808d2af0e4fa28301d132b9f89786762e4adbb09d4a01`, preserved in
`artifacts/known-good-phase18/`. The manifest carries no runtimeIdentifier field; the two platform
entrypoints are `linux-x64` and `arch-x64`. Phase 17 remains in `artifacts/known-good-phase17/`
(`23a126a4…`, DLL `17b4acfe…`); Phase 16 is in `artifacts/known-good-phase16/` (`218a8ef6…`, DLL
`9cf399f1…`); Phase 15 and Phase 13 are also preserved. Phase 18.1 was validated but **not
deployed**. See [Phase 18.1 tablet Game Center layout correction](#phase-181-tablet-game-center-layout-correction),
[Phase 18 active deployment](#phase-18-active-deployment),
[Phase 16 active deployment](#phase-16-active-deployment) and
[Phase 18 responsive NHL UI refinement](#phase-18-responsive-nhl-ui-refinement).

## Phase 17 NHL intermission labels

Recorded on 2026-12-07. Focused maintenance; no provider polling, schemas, identifiers or RIDs changed.

- **Root cause:** `clock.inIntermission` drove the generic `Intermission` label, while the authoritative
  `periodDescriptor.number` / `periodType` was available but ignored when the status line was built.
- **Fix:** `HockeyStatusLabels` derives the label from the provider period:
  - regulation periods 1–3 → `1st Intermission`, `2nd Intermission`, `3rd Intermission`
  - overtime periods 4+ → `OT Intermission`, `2nd OT Intermission`, …
  - missing, unknown or shootout period → the honest generic `Intermission`
  - no inference from the score, elapsed time or clock.
- Both `StatusLine` and `StatusText` carry the numbered label; the intermission accent and the
  period/clock suppression recognise the numbered suffix. Ordinary live, overtime, shootout, final,
  postponed and scheduled states are unchanged.
- Applied to the scoreboard widget, Sports Center and Game Center (which shares `StatusLine`).
- **Tests:** 392 total, 391 passed, 1 skipped; the focused intermission classes ran 63 tests with
  0 failures.
- **Artifact:**

```text
artifacts/Sports-Scoreboard-0.1.0.macroDeckPlugin
2,628,401 bytes, 32 entries, 7,184,450 bytes uncompressed
SHA-256 23a126a4d2b450815756016da9522683348e18ac273994aa39b09abbb7f1b61d
```

Both entrypoints contain the identical `HockeyLiveScores.dll` (SHA-256
`17b4acfe5b91aaaf02fef74293f91e3b4cbbad0e61e61ef1c15dea91a5f4cf24`);
artifact conformance 38 passed, 0 failed, 12 skipped; project conformance 34 passed, 0 failed,
16 skipped.

- **Isolated real-client check:** BUF–SEA displayed `1st Intermission` in Sports Center and Game
  Center, then transitioned to `Live 2nd 20:00`; the temporary isolated widget was removed afterwards.
  Evidence: `artifacts/phase17-evidence/`.
- **Active installation:** Phase 17 was subsequently deployed by the controlled Phase 17 deployment
  task; the active DLL is `17b4acfe…` and the plugin is healthy. Phase 18 does not change it.

## Phase 18 responsive NHL UI refinement

Recorded on 2026-12-07. UI-only work: no provider, polling, schema, identifier, SDK, RID, event-mapping,
deduplication or pagination changes. Phase 17 numbered intermissions and overtime handling are intact.

### Problems found

- Sports Center switched to the sidebar tree at six reference cells wide with no height condition.
  The portrait-tablet dialog was 800×1280 (6.7×10.7 reference cells), so it received a 28% team
  sidebar and a needlessly narrow game list. The sidebar belongs on short, wide surfaces.
- Game cards had no logo-free team identity marker, weak status hierarchy and marginal touch padding.
- Game Center packed title, meta, scorer, assists, score and details into dense low-contrast lines.
  The latest event was marked only by the word LATEST; the match header was always one row; statistics
  were always one column; pagination and Back were small.

### Changes

- **Responsive gate:** the wide Sports Center tree now requires `MinWidth = 6` reference cells and
  `MaxHeight = 7.5`. Portrait/small dialogs stay in the single-column tree. Only two full trees are
  emitted, keeping the dialog inside the host's UI payload limit (an initial three-tree attempt failed
  with `PAYLOAD_TOO_LARGE` and was removed).
- **Game cards:** abbreviation/initials badges (no logos), team-name and score alignment, a status dot
  and a chevron affordance, larger padding and inter-card spacing, and a subtle live tint. The whole
  card remains the selection button in Sports Center.
- **Game Center header:** two-row team/score header on single-column surfaces; balanced centred
  header on wide surfaces. Badges use the selected scoreboard row's abbreviations (OTT/MTL) instead of
  the provider detail payload's generic `Away`/`Home` labels. A date/status line is shown from the
  Sports Center snapshot. Back to games is a larger, high-contrast control.
- **Timeline:** a kind-coloured rail, score-after badge, separate scorer/assist/detail lines, larger
  event spacing, and tinted backgrounds for NEW and latest-live events. Every provider field is kept;
  ordering, deduplication and eight-event paging are unchanged.
- **Statistics:** the statistics panel uses a nested responsive decision: one column below six
  reference cells and two paired columns at or above six. The standard 544×576 modal stays one column;
  the 800-wide portrait panel qualifies for two.
- **Notes:** consistent panel background, padding and readable secondary text.
- No animation was added, so reduced-motion needs no special path. No logo, crest or wordmark is used.

### Responsive results (emulated CSS viewports in the actual web client)

The table records the **actual Sports Center dialog box**, not the outer browser viewport. This matters:
on landscape/desktop the modal is much smaller than the window.

| Emulated viewport | Dialog surface | Cells | Selected tree |
| --- | --- | --- | --- |
| 390×844 phone portrait | 390×844 | 3.25×7.03 | single column |
| 800×1280 tablet portrait | 800×1280 | 6.67×10.67 | single column (height gate) |
| 1280×800 tablet landscape | 544×576 | 4.53×4.80 | single column |
| 1440×900 desktop | 544×576 | 4.53×4.80 | single column |
| 1920×1080 wide desktop | 544×576 | 4.53×4.80 | single column |

The wide tree remains available for larger, short surfaces (for example an 8×6 or 10×6.7 test box)
and is covered by automated responsive tests. On the standard modal sizes the single-column tree is
the correct choice: a 28% sidebar or a 64/36 timeline split would be cramped at 544 px.

### Validation

- Warnings-as-errors build: **0 warnings, 0 errors**.
- Complete suite: **396 total, 395 passed, 1 skipped**.
- Artifact validation: 0 errors, 2 publication warnings (expected unsigned/repository/publisher).
- Artifact conformance: 38 passed, 0 failed, 12 skipped.
- Project conformance: 35 passed, 0 failed, 15 skipped.
- Evidence: `artifacts/phase18-evidence/` contains `design-assessment.md` and before/after PNGs for
  the phone list, tablet list, Game Center portrait, landscape and desktop, plus phone and wide views.

### Phase 18 artifact

```text
artifacts/Sports-Scoreboard-0.1.0.macroDeckPlugin
2,637,030 bytes, 32 entries, 7,208,866 bytes uncompressed
SHA-256 cb5c85cc85539a0cb89b81bb7faac3171c923f91b0015acd4ea8077db724d0f4
```

Both entrypoints contain the identical `HockeyLiveScores.dll` (SHA-256
`3a19a4608636c404457808d2af0e4fa28301d132b9f89786762e4adbb09d4a01`).
Phase 18 was deployed to the active installation by the controlled deployment task on 2026-12-07;
the active DLL is `3a19a460…` and plugin process `336894` is healthy. Phase 17 remains preserved as
the rollback point (`23a126a4…`, DLL `17b4acfe…`). See
[Phase 18 active deployment](#phase-18-active-deployment).

### Limitations

- **No physical device was tested.** All viewport results above were produced by emulating the CSS
  container size in the actual Macro Deck web client inside an iframe harness. They are browser
  emulation, not a claim of testing on a Fire tablet, iPad or phone.
- The selected NHL game had no provider statistics, so the two-column statistics layout is covered by
  synthetic automated tests rather than a live screenshot.
- On narrow screens the team filter is a horizontally scrollable chip strip (a control). The game list
  and page itself do not scroll horizontally.
- The wide tree is reserved for surfaces at least six reference cells wide and no taller than 7.5
  cells. The standard modal is smaller than that on landscape/desktop, so it intentionally uses the
  single-column tree.

### Phase 18 active deployment

Recorded on 2026-12-07. Deployment-only task; no source rebuild and no profile changes.

- **Artifact:** 2,637,030 bytes, SHA-256
  `cb5c85cc85539a0cb89b81bb7faac3171c923f91b0015acd4ea8077db724d0f4`; both entrypoints contain
  `3a19a4608636c404457808d2af0e4fa28301d132b9f89786762e4adbb09d4a01`.
- **Previous Phase 17 DLL:** `17b4acfe5b91aaaf02fef74293f91e3b4cbbad0e61e61ef1c15dea91a5f4cf24`,
  process `312129`.
- **Backup:** `artifacts/phase18-deploy-backups/20261207-025250/` contains the complete Phase 17
  plugin directory with data, plugin state, profile/database and pre-deployment API snapshots.
- **Install:** `POST /api/plugin-installation/install-path` with `force: true` and
  `allowUnsigned: true`; result `success=true`, `activated=true`, `rolledBack=false`, only the
  expected unsigned advisory. No host restart was needed; host PID `195904` is unchanged.
- **Active runtime:** plugin process `336894`, running and healthy; exactly one Sports Scoreboard
  integration, initialized, 3 actions and 20 variables, no issues.
- **Profile:** API folders and on-disk profile are byte-identical to the pre-deployment state; all 9
  widgets keep their IDs, positions, sizes, settings and data. Widget `89ec44e1…` remains 2 wide —
  the actual pre-deployment value — and was not corrected or overwritten.
- **Active-client checks:** the deck showed aligned scores, status dots and real `2nd Intermission`
  labels for WPG–ANA and BUF–SEA; Sports Center showed badges, names, scores, status dots and
  chevrons; Game Center for WPG–ANA showed WPG/ANA badges, `Dec 6, 2026 · 2nd Intermission`, scorer,
  assists, penalties, a 3–1 score badge, `LATEST`, page `2–9 / 9`, Older paging to `1–1 / 9`, and
  Back to games with the NHL / Live / Scheduled / Final / All games filters preserved. The provider
  supplied no additional statistics for that game.
- **Logs:** clean startup and integration initialization; no plugin exceptions, UI errors, binding
  failures or restart loop; no new background service or autostart entry.
- **Physical device:** not tested. The active client was verified in the desktop web client;
  emulated viewport evidence remains in `artifacts/phase18-evidence/` and physical tablet
  verification remains for the user.
- **Rollback:** not required.

## Phase 18.1 tablet Game Center layout correction

Recorded on 2026-12-07. Focused UI correction based on the user's physical-tablet photo. No provider,
polling, mapping, ordering, deduplication, pagination, navigation, schema, identifier, SDK or RID
changes.

### Problem

The Phase 18 Game Center used a 64/36 split on large tablet surfaces: a narrow scoring-timeline column
and a right-hand statistics/notes column. The user's physical-tablet photo shows the timeline squeezed
into a narrow strip, event details wrapping awkwardly and a large unused gap beside the empty
statistics panel. The standard desktop modal was already the compact single-column view and looked
good.

### Changes

- **Tablet surfaces stay single-column.** The wide Sports Center tree now requires at least
  **12 reference cells** (and a short surface), so tablet dialogs (roughly 6–11 cells wide) use the
  full-width Game Center. The two-column desktop split is retained only for genuinely wide surfaces.
- **One scrollable tablet page.** The narrow Game Center is now a single vertical scroll:
  game header → scoring timeline (full width) → statistics → notes. Statistics and notes no longer
  take horizontal or vertical space from the timeline; an empty statistics state is a compact panel
  below the timeline.
- **Three-part event cards.** Each tablet event card uses:
  - left: period and game clock in a consistent column;
  - centre: a prominent GOAL (green) or PENALTY/CARD (amber) pill, with the power-play/short-handed/
    overtime qualifier when supplied;
  - right: scorer/penalised player, assists, drawn-by, duration, description, score-after badge and
    NEW/LATEST marker.
- **Timeline structure.** A left gutter with a connecting vertical line and coloured event dot;
  distinct card backgrounds; latest/new cards tinted; chronological order unchanged.
- **No clipped details.** The score-after badge reserves a consistent width; NEW/LATEST moved into
  the event-type column where it has room; player/detail text wraps naturally.
- **Desktop preserved.** Event rows below six reference cells keep the compact Phase 18 appearance;
  genuinely wide desktop surfaces keep the existing two-column layout.

### Responsive verification

The before/after screenshots use the actual isolated Macro Deck web client with a test-only modal-size
override to emulate the larger physical-tablet surface. This is **emulated container sizing**, not a
physical-device retest.

| Emulated dialog content | Before (Phase 18) | After (Phase 18.1) |
| --- | --- | --- |
| 1000×635 tablet landscape | narrow timeline + right statistics/notes | full-width timeline, cards, statistics/notes below |
| 800×1035 tablet portrait | compact stacked rows | full-width three-part cards, statistics/notes below |
| 544×511 desktop | compact stacked rows | unchanged compact stacked rows |
| 1000×635 Sports Center list | sidebar + list | full-width list |

Evidence: `artifacts/phase18.1-evidence/` contains the before images, after top/bottom images for
landscape and portrait, the desktop view and the landscape list.

### Validation

- Warnings-as-errors build: **0 warnings, 0 errors**.
- Complete suite: **397 total, 396 passed, 1 skipped**.
- Artifact validation: 0 errors, 2 publication warnings.
- Artifact conformance: 38 passed, 0 failed, 12 skipped.
- Project conformance: 35 passed, 0 failed, 15 skipped.
- Phase 18 artifact preserved at `artifacts/known-good-phase18/` (`cb5c85cc…`).

### Phase 18.1 artifact

```text
artifacts/Sports-Scoreboard-0.1.0.macroDeckPlugin
2,639,845 bytes, 32 entries, 7,218,354 bytes uncompressed
SHA-256 3334f2626b71e91a048374287dadafe34cbd16a4ff60abe99d118aba66064682
```

Both entrypoints contain the identical `HockeyLiveScores.dll` (SHA-256
`cd30964558ce12af70b842b2cd6ab56040b55a9b7c388f9a0fd3e979153cd016`).
Phase 18.1 was **not deployed**; the active installation remains Phase 18 (`3a19a460…`), healthy, with
the same 9-widget profile and 3 actions / 20 variables.

### Limitations

- **Physical tablet verification remains for the user.** The user supplied a physical-tablet photo
  for diagnosis, but the after screenshots are emulated container sizes in the actual client, not a
  physical-device retest.
- The selected live NHL game had no provider statistics, so the two-column statistics rendering is
  covered by synthetic tests rather than a live statistics screenshot.
- A timeline page with eight tall cards scrolls vertically; this is expected page scrolling, not
  clipping.

### Team identity and logo licensing

The plugin deliberately uses team abbreviations and names. No NHL, NBA, MLB or football/soccer club
logo is bundled, downloaded, hotlinked or redistributed. Publicly accessible images, provider logo
URLs, open-source repository presence and freely available data do not establish redistribution rights.

A future logo set may be added only with an explicit written licence that permits redistribution of the
artwork inside a Macro Deck plugin distributed to other users. Record the exact licence or permission,
the rights holder and covered assets, whether package redistribution is allowed, required
attribution/notice, modification restrictions and termination/revocation terms. No licensed logo set is
currently available, so no logo files or URLs are included.

## Phase 18.4 sport branding and source transparency

Recorded on 2026-12-07. The release candidate was installed into the active Macro Deck 3.0.4
installation for owner testing. The source repository is now public; the package remains unsigned and
has not been submitted to or approved by the Macro Deck Store.

### Changes

- Five original full-colour symbols (hockey puck, basketball, baseball, soccer ball and a neutral
  Sports Center trophy) replace the text-only header identity. The SVG sources and 256-pixel PNG
  renditions are in
  `src/HockeyLiveScores/Assets/SportIcons/`; the PNGs are embedded in the DLL and registered through
  the host UI resource registry. No official league logo, team crest, mascot or provider artwork is
  bundled, and no remote image is loaded.
- A small information control in the Sports Center and Game Center headers opens a
  compact source view. It shows the verified provider, endpoint, official/third-party status, ODbL
  attribution for Soccer, the live/current/cached/unavailable state and the last successful refresh
  time when the snapshot carries one. It adds no provider request and never invents a refresh time.
- Provider names and disclosures are shared in one catalogue and are verified against the provider
  clients: NHL Stats API (official), ESPN data services (third-party, undocumented), MLB Stats API
  (official), OpenLigaDB (ODbL 1.0, data only).
- The Phase 18.4 in-tile information button was removed because its interactive child intercepted the
  tile press and stopped the scoreboard from opening Sports Center. Source information remains in the
  Sports Center and Game Center headers, and clicking a scoreboard again opens Sports Center reliably.
- The five icon masters use bolder silhouettes for 32/48/64-pixel display; the hockey symbol is a
  full-colour puck matching the detailed object style of the other sport symbols, and the Sports Center
  uses a neutral trophy.
- No provider, endpoint, polling interval, score/state/caching logic, plugin id, widget type id or
  widget identity changed.

### Candidate artifact

| Item | Value |
| --- | --- |
| Artifact | `release/Sports-Scoreboard-0.1.0.macroDeckPlugin` |
| Size | 2,892,741 bytes |
| SHA-256 | `431d9b8cf10936c6dd12a0892cbacdd03f3631dbca9a8992f41d1fb5a42697a5` |
| Installed linux-x64 DLL | `5714cdccdab52c98c444ee6292d54c31b4ac0df4bdd870e1788fb0b2ec4eaaf2` |
| Installed arch-x64 DLL | same |
| Signature | unsigned; expected advisory only |

### Validation

- Build: `0` warnings, `0` errors with `TreatWarningsAsErrors=true`.
- Tests: 511 total, 510 passed, 0 failed, 1 skipped (manual live NHL smoke test).
- Artifact validation: 0 errors, 2 expected publication warnings (no `publisher`, no `repository`).
- Artifact conformance: 38 passed, 0 failed, 12 skipped.
- Fire HD 10 Companion (1920×1200, native app 26.4.5): the approved 3×1 layout, tile click, Sports
  Center, Game Center, Back/Close and repeated opening/closing were physically checked. The latest
  2×1 typography refinement was verified with the actual Macro Deck renderer at 252×120, not physically
  swapped on the tablet.
- Sports Center source panels were physically opened for NHL, NBA and Soccer with the real provider,
  endpoint, disclosure, refresh time and ODbL attribution; NHL and Soccer Close controls worked.
- Provider reachability on 2026-12-07: NHL 4 games, NBA 4 events, MLB 0 games (off-season), OpenLigaDB
  306 records.
- MLB source content and icon rendering at the tested display sizes are covered by automated tests;
  the active profile has only NHL scoreboards, so the MLB panel was not physically switched on the
  tablet.

### Backup and rollback

`artifacts/phase18.4-production-backups/20261207-160515/` contains the complete Phase 18.3.4 plugin
directory, active profile, host state, API snapshots, the exact Phase 18.3.4 rollback artifact and a
verified `rollback.sh`. The owner-managed profile was not changed by this release; the original
production DLL was `2be25d05…`.

### Licensing

See [docs/ASSET-LICENSES.md](docs/ASSET-LICENSES.md) and
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). The symbols are original MIT-licensed artwork, not
official league marks. The data remains subject to its providers' terms.

## Phase 16 active deployment

Recorded on 2026-12-07. The validated Game Center build was installed into the **active** Macro Deck
3.0.4 installation with the host's supported local-install API.

- **Artifact:** `artifacts/Sports-Scoreboard-0.1.0.macroDeckPlugin`, 2,627,412 bytes, SHA-256
  `218a8ef69aacd5a5c6802c2bdb681e531f0813de391a81edb85ca5472c357187`; both entrypoints contain
  `9cf399f1e1c70583cea91014837b9fdaaa42935863008e2885d5f92e1baeb364`.
- **Previous version:** Sports Scoreboard 0.1.0, Phase 15, DLL
  `5dcee503929cdd02bd0c14a72abb2fd330186d9fdda8200bd35206c09b5c4904`.
- **Backups:** `artifacts/phase16-backups/20261206-204845/` (complete Phase 15 plugin directory,
  profile set, integration states, plugin runtime/process records, and a consistent SQLite database
  copy) plus host backup
  `20261207T014845Z-1778551cbc134790bb27473f50b66d46.macroDeckBackup` (7,205,551 bytes).
- **Install:** `POST /api/plugin-installation/install-path` with `force: true` and
  `allowUnsigned: true`. The installer stopped and replaced the plugin, activated it, and restarted it;
  no Macro Deck host restart was required. Only the expected unsigned advisory was returned.
- **Loaded DLL:** `9cf399f1…`; plugin process `282405`, running and healthy.
- **Integration:** exactly one `com.example.hockey-live-scores` / Sports Scoreboard, enabled and
  initialized, 3 actions and 20 variables. No duplicate integration.
- **Profile:** 9 widgets before and after; identical IDs, positions and data. The existing
  `cbb9e948…` 4×3 NHL-all and `89ec44e1…` 3×2 NHL-MTL scoreboard widgets were preserved.
- **Active client (official web client on the active host):**
  - NHL: opened Sports Center from the MTL widget, selected OTT–MTL, and Game Center showed the 0–1
    Intermission score and five-event timeline with the LATEST goal and penalties.
  - Back to games returned to the Sports Center filters and game list.
  - NBA: temporarily switched the open modal to NBA, opened the live Clippers–Timberwolves game, and
    observed clock 1:25 → 1:24, score 75–77 → 75–78 and event count 80 → 81 with no duplicate events.
  - Soccer: Fulham–Everton opened with the honest “Awaiting update” state and OpenLigaDB limitation
    notes; no events were invented.
- **Logs:** no plugin load failure, `UiViewException`, `MALFORMED_ENVELOPE`, `PAYLOAD_TOO_LARGE` or
  binding error after the install. The only install-time exceptions were the expected disconnected UI
  sessions while the old plugin stopped, plus an unrelated expired host auth token.
- **Autostart:** no new systemd/autostart entry; the existing on-demand managed-plugin behavior is
  unchanged.
- **Rollback:** not needed.

Evidence: `artifacts/phase16-evidence/` (`01-active-deck-before.png` through
`07-active-deck-after.png`, `host-log-excerpt.txt`, `state.txt`).

## Phase 15 active deployment

Recorded on 2026-12-07. Sports Scoreboard was deployed into the **active** Macro Deck 3.0.4 installation.

- **Pre-deployment backup:** `artifacts/phase15-backups/20261206-194816/` (profile, `.bak`,
  integration states, plugin runtime/process records, Canadiens unit files) plus the host backup
  `20261207T004827Z-70079179ffec4f3c93834ffcb6d84f85.macroDeckBackup` (3,865,338 bytes).
- **Canadiens POC:** already uninstalled by the user at 19:40:49 (`UserRequested`, data not retained).
  Its systemd user units are disabled and inactive; no Canadiens processes remain.
- **Sports plugin:** installed from `Sports-Scoreboard-0.1.0.macroDeckPlugin` after SHA-256 verification,
  activated as a fresh install (the previous plugin registration had been removed).
- **Active profile:** 7 widgets at deployment time; no scoreboard widgets remained (the user removed them
  before deployment). No unrelated layout changes were made.
- **Integration:** `com.example.hockey-live-scores` / **Sports Scoreboard**, enabled and initialized,
  3 actions, 20 variables and the widget-type provider. No duplicate or old-name entry.
- **Active official web client:** rendered the Sports Scoreboard tile; Sports Center opened; NHL, NBA,
  MLB and Soccer were all verified. A temporary 2×1 tile used for the Sports Center test was removed,
  and the profile returned to the identical 7-widget state.
- **Processes:** one managed Sports Scoreboard plugin process, healthy; no Canadiens or orphaned
  processes. The Canadiens units are disabled, so no background server starts at login.
- **Installed DLL SHA-256:** `5dcee503929cdd02bd0c14a72abb2fd330186d9fdda8200bd35206c09b5c4904`,
  matching both artifact entrypoints.

## Phase 14 release readiness and branding

Recorded on 2026-12-07 with .NET SDK `10.0.114`, plugin CLI `3.1.0` and Macro Deck host `3.0.4`.
The product is now branded **Sports Scoreboard**, described as **Scores, schedules and game status**.
The **Sports Center** modal name is unchanged.

### Branding changes (user-facing only)

- Manifest display name and description.
- Widget-picker display name (`Widget.Name`, resolved from the plugin's localization).
- Integration/config entry title and the two configuration messages.
- Integration startup/shutdown log messages.
- README, installation and release documentation.

### Identifiers explicitly confirmed unchanged

- Plugin id `com.example.hockey-live-scores`.
- Widget type id `com.example.hockey-live-scores::scoreboard`.
- C# namespaces, assembly name and executable `HockeyLiveScores.dll`.
- Configuration property names and schemas; provider architecture and sport ids.
- Macro Deck SDK/package pins (`3.1.0`, `MacroDeckSdkVersion`) and both RIDs.

### Publisher, repository and signing

The creator is QcDragonz. The source repository is public, but the manifest does not declare a
`repository`, and no formal GitHub Release has been created; `publisher` and `repository` therefore
remain absent from the release manifest. The official Macro Deck documentation states that
Store artifacts are signed server-side by the Creator Portal and that plugin authors never hold a
signing key. `macrodeck-plugin sign` is for packages distributed outside the Store and requires a
Creator Portal-issued certificate and private key, which this project does not have. The artifact
therefore remains **unsigned**; `macrodeck-plugin verify` reports `signature-missing`, which is the
honest status. Package validation reports 0 errors and the two expected publication warnings for the
missing publisher and repository.

### Isolated installation lifecycle

The test host used a temporary `HOME`, `MACRO_DECK_DATA_DIRECTORY`, `TMPDIR`, private `DBus` session and
a temporary `phase14` account. The active profile was not installed into or configured.

| Step | Result |
| --- | --- |
| Fresh isolated host + Phase 13 install | PASS; old display name `Hockey Live Scores`, healthy |
| Existing legacy widget `{"team":"MTL"}` | PASS; rendered without recreation |
| Existing Phase 13 widget (full NBA shape) | PASS; rendered unchanged |
| Upgrade to Phase 14 | PASS; `Sports Scoreboard`, new description, both config strings byte-identical |
| Sports Center from the legacy widget | PASS; `NHL · Montreal Canadiens · 1 LIVE`, only OTT–MTL |
| Rollback to Phase 13 | PASS; old name restored, both configs unchanged, healthy |
| Re-upgrade to Phase 14 | PASS; new name, healthy |
| Removal (data retained) | PASS; runtime list empty, no plugin process, version files removed |
| Fresh Phase 14 install after removal | PASS; activated, healthy, both widgets rendered |
| Orphaned processes | PASS; no isolated host, plugin, WebKit or portal process remained |
| Active profile | No plugin install or configuration was performed against it; active plugin DLL hash unchanged; account unchanged |

### Final artifact

```text
artifacts/Sports-Scoreboard-0.1.0.macroDeckPlugin
2,542,411 bytes, 32 entries, 6,946,314 bytes uncompressed
SHA-256 6f006246ea2ea764aacb7e2196d9b10853586464076b2e757e7a257fb092460e
```

**Phase 14.1:** the package was renamed from the builder's plugin-id filename to
`Sports-Scoreboard-0.1.0.macroDeckPlugin`. Its bytes, embedded manifest and SHA-256 are unchanged. The
renamed package was validated, inspected, conformance-tested and installed successfully in the isolated
host.

Both entrypoints contain the identical `HockeyLiveScores.dll` (SHA-256
`5dcee503929cdd02bd0c14a72abb2fd330186d9fdda8200bd35206c09b5c4904`), and the DLL installed in the
isolated host matched that hash. The full lifecycle sequence was exercised in the isolated host; after
the last visible-name correction, this exact final artifact was reinstalled and re-verified for
installation, display name, configuration preservation and the Sports Center. The Phase 13 artifact is preserved unchanged as the known-good rollback
reference at `artifacts/known-good-phase13/com.example.hockey-live-scores-0.1.0.macroDeckPlugin`
(SHA-256 `c1fa20bb4809cca8ec81da22b72bf9266566118bf906c8bceba2793f33df936f`).

| Check | Result |
| --- | --- |
| Release build | PASS; 0 warnings, 0 errors |
| Warnings-as-errors build | PASS; 0 warnings, 0 errors |
| Full test suite | PASS; 380 total, 379 passed, 1 skipped, 0 failed |
| Manifest / artifact validation | PASS at package level; 0 errors, 2 publication warnings |
| Artifact inspection | PASS; `Sports Scoreboard`, both RIDs, framework-dependent `dotnet 10.0`, unsigned |
| Artifact conformance (host RID) | PASS; 38 passed, 0 failed, 12 skipped |
| Project conformance | PASS; 34 passed, 0 failed, 16 skipped |

Historical Phase 14 evidence screenshots were kept in the original development workspace and are not
included in this handoff repository.

Phase 15 deployed this package into the active installation; see above.

## Phase 13 validation results

Recorded on 2026-12-06/07 with .NET SDK `10.0.114`, plugin CLI `3.1.0` and Macro Deck host `3.0.4`.
Phase 13 installed and exercised the artifact only in an isolated host: a temporary `HOME`,
`MACRO_DECK_DATA_DIRECTORY`, `TMPDIR`, private `DBus` session and a temporary `phase13` account. The
active Macro Deck profile was not used for installation, configuration or validation.

### `arch-x64` artifact conformance

The Arch CLI reports the host RID as `arch-x64`, while the host's bundled `dotnet` runtime reports
`linux-x64`. The host manifest schema has no `arch-x64` → `linux-x64` fallback (only silicon fallbacks
exist), so a `linux-x64`-only artifact failed conformance with `subject-launch-failed` and
`declares no entrypoint for 'arch-x64' or its fallbacks`.

The fix keeps the real `linux-x64` target and adds an `arch-x64` entrypoint staged from the **same**
`dotnet publish -r linux-x64` output into `runtimes/arch-x64`. `manifest.json` now declares both
entrypoints, and `macrodeck-build.json` builds both from the same publish settings. Nothing about the
Linux target, the plugin id, the widget type id, the SDK pins or the manifest RID was changed.

### Final artifact

```text
artifacts/known-good-phase13/com.example.hockey-live-scores-0.1.0.macroDeckPlugin
2,542,545 bytes, 32 entries, 6,946,385 bytes uncompressed
SHA-256 c1fa20bb4809cca8ec81da22b72bf9266566118bf906c8bceba2793f33df936f
```

This is the preserved Phase 13 artifact (unchanged, used as the rollback reference in Phase 14).

Both entrypoints contain the identical `HockeyLiveScores.dll` (SHA-256
`619d821359f66dd072e2d43fddeeb7464ed1e56e9615ae500b1743da82d59cc8`), and the DLL installed in the
isolated host matched that hash.

| Check | Result |
| --- | --- |
| Dual-RID build | PASS; `arch-x64` and `linux-x64` built from the same publish |
| Full test suite | PASS; 380 total, 379 passed, 1 skipped, 0 failed |
| Artifact validation | PASS at package level; 0 errors, 2 publication warnings (`publisher`, `repository`) |
| Artifact inspection | PASS; `arch-x64` and `linux-x64`, framework-dependent `dotnet 10.0`, 32 entries, unsigned |
| Artifact conformance (host RID) | PASS; 38 passed, 0 failed, 12 skipped (previously `subject-launch-failed`) |
| Project conformance | PASS; 34 passed, 0 failed, 16 skipped |
| Isolated install | PASS; `activated: true`, only the expected `unsigned` advisory, no rollback |
| Final artifact in real client | PASS; installed `0.1.0` served the identical DLL hash |
| Deck rendering | PASS; NHL, NBA, MLB and Soccer tiles rendered in the official web client |
| Sports Center (NHL/MTL) | PASS; header `NHL · Montreal Canadiens · 1 LIVE`, only OTT–MTL listed, MTL selected |
| Sports Center (Soccer/Arsenal) | PASS; `Soccer · Premier League · 1 team`, Arsenal selected, ODbL 1.0 attribution |
| Compact display mode | PASS; abbreviations, no clock/start-time detail |
| Detailed display mode | PASS; period clock, start time and final detail |
| State visibility (`Live` only) | PASS; only the three live games, scheduled/final hidden |
| State visibility (`Scheduled`+`Final`) | PASS; scheduled and final games only, live games hidden |
| JSON-string widget data | PASS; real host stores widget data as a JSON string and the action/modal parses it |
| Plugin stop | PASS; exit code `0` 41 ms after the request, state `stopped`, reason `user_requested` |
| Plugin start | PASS; new PID, state `running`, health `healthy` |
| Orphaned processes | PASS; no isolated host, plugin, WebKit or portal process remained |
| Active profile | PASS; no install or configuration in the active profile; active plugin file hash unchanged; account unchanged |
| Desktop pointer/keyboard injection | BLOCKED; KDE Wayland shows a `Remote Control` portal prompt for `xdotool`, and `wtype` reports no virtual-keyboard protocol |

Because desktop input injection is blocked by the compositor permission prompt, the real-client visual
checks used Macro Deck's official web client, paired to the isolated host. The web client is a real
Macro Deck client: it registered its own client id, triggered the widget's `onShortPress` action, and
rendered the host-brokered modal. Historical Phase 13 evidence screenshots were kept in the original
development workspace and are not included in this handoff repository.

No Phase 14 work was started.

## Phase 3 validation results

Recorded on 2026-12-05 with .NET SDK `10.0.114`, Macro Deck host `3.0.4` installed, and plugin CLI
`3.1.0`.

| Check | Result |
| --- | --- |
| `dotnet restore` | Passed |
| Release build | Passed, 0 warnings, 0 errors |
| Warnings-as-errors build | Passed, 0 warnings, 0 errors |
| Unit tests | 216 passed, 1 skipped, 0 failed |
| Skipped test | Optional live NHL smoke test, `Skip` by default, never run automatically |
| Vulnerable packages | None reported for either project |
| Deprecated packages | None reported for either project |
| Floating versions | None |
| Development manifest validation | Passed, 0 errors, 0 warnings |
| Publication manifest validation | 2 expected errors: `publisher` and `repository` are missing |
| `macrodeck-plugin build` / pack | Passed; artifact produced with 2 publication warnings |
| Artifact validation | Passed at package level, 0 errors, 2 publication warnings |
| Artifact inspection | Passed; `linux-x64`, framework-dependent `dotnet 10.0`, 17 entries |
| Project conformance | Passed; 32 passed, 0 failed, 18 skipped |
| Published-DLL conformance | Passed; 31 passed, 0 failed, 19 skipped |
| Artifact conformance | Blocked by host `arch-x64` vs declared `linux-x64` |
| Linux x64 output | Verified; no apphost in the publish directory, `HockeyLiveScores.dll` is the entrypoint |
| Pinned versions | Verified in `project.assets.json`, `deps.json`, and the packed manifest |

The skipped conformance checks require capabilities this plugin does not declare (a variable catalog,
writable variables, icon-provider actions, weather, pages, and similar). They are not failures.

## Phase 2 validation results

Recorded earlier during Phase 2 with the same SDK and CLI, for reference.

| Check | Result |
| --- | --- |
| Unit tests | 120 passed, 1 skipped, 0 failed |
| Project conformance | Passed; 24 passed, 0 failed, 26 skipped |
| Published-DLL conformance | Passed; 24 passed, 0 failed, 26 skipped |

## Provisional metadata and publication warnings

The current identity is suitable for community distribution from this repository. The items below are
provisional metadata and validation warnings, not a confirmed checklist of Macro Deck Store
requirements.

- **Plugin id:** `com.example.hockey-live-scores` is the current provisional plugin id. Whether it is
  suitable for Store publication must be checked against the current official Macro Deck Creator
  Guidelines.
- **Publisher:** the creator identity is QcDragonz. No Creator Portal publisher registration is
  claimed. For Store publication, `publisher.name` would need to match the registered Creator Portal
  owner.
- **Repository:** the source repository is public at
  https://github.com/qcdragonz/Sports-Scoreboard-for-Macro-Deck. The manifest does not yet declare that
  URL. The `v0.1.0` GitHub community release is published; the package manifest is unchanged.
- **Icon:** `Assets/icon.svg` is a provisional puck icon, not final plugin branding.
- **Version:** `0.1.0` is a provisional scaffold version.
- **Publication validation:** `macrodeck-plugin validate --level Publication` currently reports exactly
  two errors, for the missing publisher and repository. Development and package validation pass. These
  are CLI validation findings; they have not been established as formal Macro Deck Store rejection
  criteria.

Phase 14 re-checked the official signing documentation: Store artifacts are signed server-side by the
Creator Portal, and plugin authors never hold a signing key. `macrodeck-plugin sign` is only for packages
distributed outside the Store and requires a Creator Portal-issued certificate and private key, neither
of which exists for this project. The artifact therefore remains unsigned and no signature is claimed.

Before any Store submission, also re-check the current Macro Deck Creator Guidelines, the blocked
package policy, the minimum SDK version, the allowed Macro Deck package list, signing requirements, and
per-platform conformance reports. No Creator Portal publisher registration is claimed and nothing was
signed. The package is published as a GitHub community release asset (`v0.1.0`); it has not been
submitted to the Macro Deck Store.

## Remaining limitations

- The packaged artifact is unsigned. It installs only after the host's explicit unsigned confirmation,
  remains marked unverified, and is not suitable for public Store distribution as-is. Phase 14 confirmed
  that Store signing is server-side through the Creator Portal; no local signing key or certificate is
  available, so the unsigned advisory is retained honestly.
- The Sports Scoreboard shows the current local date only. There is no date picker, historical board or
  future-date board in v1.
- The scoreboard has no embedded scrolling list. Deck tiles are a fixed box and the official `ui.list`
  component is documented for dialogs, not deck tiles; Automatic shows up to six rows and Detailed up to
  eight on large layouts.
- Widget configuration now covers team scope, multi-team selection, state filters, information
  visibility and display mode. Game Center now provides the per-game detail view; per-widget
  appearance/fonts are still not implemented.
- Phase 13 performed the deck-level visual test of the final artifact in an isolated host, including
  NHL/NBA/MLB/Soccer tile rendering, the Sports Center dialogs and display/state options. The active
  profile was still not used; installing there remains the user's choice.
- The Sports Center starts with the widget's team and state scope and can temporarily change both.
  Display visibility and presentation preferences are tile-specific and are not mirrored in the expanded
  modal.
- Only NHL, NBA, MLB and Soccer are implemented. The sport selector contains only providers in the
  registry; NFL is intentionally absent.
- NBA uses an undocumented, unsupported ESPN scoreboard endpoint under ESPN/Disney terms that restrict
  automated scraping and commercial use. It is isolated to personal, non-commercial local use and may
  change, rate-limit or disappear without notice.
- MLB uses the public MLB Stats API under MLB's copyright/terms; it provides no SLA and can change.
  Current-date verification occurred during the offseason and was empty as expected; live situation
  fields were verified structurally but not observed live in this environment.
- The MLB provider covers current-date scores, schedules, inning/half, outs, count and base occupancy
  when supplied, plus final/extra-inning information. It does not add standings, season statistics,
  historical games or future-date navigation.
- Soccer uses OpenLigaDB, a community-maintained source with no SLA. Coverage is selective: La Liga,
  Serie A and Ligue 1 were not available in the current catalog and are not offered. Live matches have no
  reliable clock or explicit live flag, so the UI says `In progress`/`Awaiting update`, never `LIVE`.
  Club logos, crests and TeamIconUrl artwork are not used; ODbL covers the data, not those marks.
- Soccer is competition-first and supports one competition per widget. Multi-competition aggregation,
  lineups, formations, player statistics, standings, betting data and video highlights are not included.
- The NBA provider covers current-date scores, schedules, live quarter/clock, halftime, final and OT. It
  does not add standings, season statistics, historical games or future-date navigation.
- Game Center depends on the provider detail endpoints: NHL play-by-play, the ESPN NBA summary, the MLB
  feed/live and OpenLigaDB single-match data. A field the source omits is shown as not provided; no
  player, assist, event or statistic is invented.
- NBA Game Center inherits the undocumented ESPN summary endpoint and its terms; it may change,
  rate-limit or disappear. MLB Game Center is unavailable while the current date has no games
  (offseason). Today's OpenLigaDB fixtures may have no event data; the match opens with an
  awaiting/empty state.
- OpenLigaDB does not provide assists, cards or substitutions, so Soccer Game Center marks those
  unavailable. No licensed player or team artwork is used for any sport.
- The complete Game Center history is paged in groups of eight events to stay within the host's UI
  message limit.
- Modal team and state changes are temporary by design. They filter the shared snapshot locally and never
  write the widget's saved configuration.
- A postponed/canceled/suspended/unknown game is shown only with all three state filters enabled; the
  three requested categories do not invent a fourth filter for those rows.
- Button templates that reference a value the current game does not have, such as a score before the
  first goal, render the host's `n/v` marker. Use `{{ vars.hockey_matchup }}` and
  `{{ vars.hockey_status_line }}` when a scheduled game should always show readable text.
- `PRE`, `PPD`, `CANC`, and `SUSP` mappings are taken from the published code list but were not observed
  in the current-season sample. Exact behavior for those states must remain conservative until confirmed.
- The schedule response has no end time. The final display window uses the observed final timestamp
  rather than an inferred end time, and the two-hour window is measured from that observation.
- The landing response has no `gameOutcome`; overtime and shootout finals fall back to the landing
  `periodDescriptor` or the schedule's `outcome.lastPeriodType`.
- When the NHL provider omits or makes the period ambiguous, the intermission label remains the generic
  `Intermission`; it is never inferred from the score, elapsed time or clock.
- The optional live smoke test contacts the real NHL API only when its `Skip` argument is removed
  explicitly. It is not part of ordinary builds or test runs.
- CLI artifact conformance was blocked in earlier phases by the host `arch-x64` versus manifest
  `linux-x64` mismatch. Phase 13 resolved it with a dual-RID artifact; conformance now passes with
  38 passed, 0 failed and 12 skipped.
- This is a community release published in the public source repository and as the `v0.1.0` GitHub
  Release. The package is not signed or Store-approved.

## Scope guardrails

Phase 12 deliberately does **not** contain:

- NFL data providers, placeholder sports or fake data;
- official NHL/NBA/MLB/Soccer league logos, club crests, branded provider artwork or external images;
  the plugin uses original full-colour sport symbols instead;
- a browser page, local web server, separate application or background service for the modal;
- a date picker, multi-date boards, historical results, standings or season statistics;
- an embedded scrolling list on a deck tile; the dialog uses its own scrollable list;
- plugin-global multi-game variables or a second plugin-global configuration entry;
- per-widget appearance/font editors or new widget types;
- French or any language other than English in v1;
- publication, signing, release automation, GitHub workflows, tags, or uploads;
- new external providers or APIs beyond the existing NHL, ESPN NBA, MLB Stats and OpenLigaDB
  providers (Game Center uses their detail endpoints only), telemetry, credentials, paid subscriptions
  or undocumented dependencies beyond the documented provider isolation;
- any change to the provisional manifest identity, the SDK and package pins, the `linux-x64` RID, or the
  Phase 1 build settings;
- any installation into the active Macro Deck profile or changes to unrelated profiles/databases.

Store readiness and Store distribution are not claimed. The source repository is public and the
`v0.1.0` GitHub community release is published, but no Macro Deck Store submission has been made.

## License

The plugin source code in this repository is licensed under the MIT License; see [LICENSE](LICENSE).
The MIT license does not cover NHL, NBA, MLB, Soccer or ESPN data, trademarks, team names, logos, club
crests, or any other third-party material. NBA data comes from an undocumented ESPN endpoint and remains
subject to ESPN's terms; MLB data comes from the MLB Stats API and remains subject to MLB's
copyright/terms; Soccer data comes from OpenLigaDB under ODbL 1.0 and club names/crests are not covered
by that licence. Do not add NHL/NBA/MLB/Soccer logos or other protected marks without confirming the
applicable rights.

The packed artifact contains third-party assemblies (Macro Deck SDK/hosting packages and Serilog
packages) under the Apache License 2.0. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and
[LICENSES/Apache-2.0.txt](LICENSES/Apache-2.0.txt). Those two notice/licence files are repository
documents, not package entries, so distribute them alongside the `.macroDeckPlugin` file (or add them
to the plugin payload) when sharing it outside this repository.

## Phase 2 scope (historical)

Phase 2 deliberately did **not** contain:

- polling, adaptive scheduling, backoff, caching, or background services;
- Macro Deck variables, actions, state provider, widgets, or config flow;
- persistence, telemetry, credentials, or undocumented external dependencies;
- GitHub workflows, tags, releases, services, daemons, or systemd units;
- any change to the provisional manifest identity or the Phase 1 build settings;
- any changes to the installed Macro Deck application or unrelated system configuration.

Phase 3 was approved before Phase 4 started, Phase 4 was approved before Phase 5 started, Phase 5 was approved before Phase 6 started, Phase 6 was approved before Phase 7 started, Phase 7 was approved before Phase 8 started, and Phase 8 was approved before Phase 9 started, and Phase 9 was approved before Phase 10 started.
