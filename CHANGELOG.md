# Changelog

## 2026-12-07 — GitHub community release (v0.1.0)

Initial community release. The `v0.1.0` GitHub Release was published at
`2026-12-08T04:24:37Z` for commit `d4dcb8f5f6bcab3c70bfd91e8ef64bddb868f60e`:
https://github.com/qcdragonz/Sports-Scoreboard-for-Macro-Deck/releases/tag/v0.1.0

- Assets: `Sports-Scoreboard-0.1.0.macroDeckPlugin` and
  `Sports-Scoreboard-0.1.0-release-bundle.zip` (the package plus `LICENSE`,
  `THIRD-PARTY-NOTICES.md` and `LICENSES/Apache-2.0.txt`).
- Package SHA-256: `431d9b8cf10936c6dd12a0892cbacdd03f3631dbca9a8992f41d1fb5a42697a5`.
- The package remains unsigned. No Macro Deck Store submission or Discord announcement was made.

## 0.1.0-phase18.4 — 2026-12-07

Published in the public source repository. No formal GitHub Release or version tag has been created;
not signed, Store-submitted, Store-approved or announced on Discord.

### Supported product

- NHL, NBA, MLB and Soccer. NFL is not supported.

### Artwork

- Five original full-colour symbols: black NHL puck, NBA basketball, MLB baseball, Soccer ball and a
  neutral Sports Center trophy.
- Initials badges remain the team identity; no league, team, provider or mascot artwork is bundled.
- `Assets/icon.svg` remains a provisional puck icon, not final plugin branding.

### Data-source transparency

- Compact source view in Sports Center and Game Center headers.
- Provider, endpoint, official/third-party disclosure, real live/cached/unavailable state and last
  refresh only when the snapshot carries one.
- OpenLigaDB ODbL attribution with an explicit caveat that ODbL does not cover club crests or artwork.
- No endorsement or sponsorship claim.

### Single-team scoreboard

- Single-team widgets use the team schedule provider for the latest completed result, next scheduled
  game and a live game when present.
- The tile no longer depends on today's date; a no-game day still shows recent and upcoming fixtures.
- Multi-team daily scoreboard behaviour is unchanged.

### Responsive layouts

- 1×1 focused presentation.
- 1×2 tall vertical result/next composition.
- 2×1 wide three-section layout with revised proportions and typography. The final pass made the
  score and next opponent the dominant 37.2-pixel lines, enlarged `MTL` to 15.6 pixels, the identity
  title to 17.4 pixels and date/time to 19.2 pixels, and kept the `LAST`/`NEXT` labels deliberately
  small at 5.4 pixels.
- 2×2 balanced result list.
- 3×2 larger result list.
- 3×1 wide layout with larger type, previous-result detail and full next date/time.

### Fixes

- Removed the in-tile information button that intercepted tile presses in an earlier 18.4 build.
- Restored reliable scoreboard → Sports Center and game row → Game Center opening.

### Validation

- Build: 0 warnings, 0 errors.
- Tests: 511 total, 510 passed, 0 failed, 1 skipped.
- Artifact conformance: 38 passed, 0 failed, 12 skipped.
