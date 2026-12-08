# Validation results

Phase 18.4 release validation, 2026-12-07. The package is published in the public source repository.

These are the final Phase 18.4 results recorded before the documentation-only cleanup. The cleanup did
not rebuild the plugin, rerun the binary or change the installed package.

## Build and automated tests

| Check | Result |
| --- | --- |
| Build | 0 warnings, 0 errors |
| Test suite | 511 total, 510 passed, 0 failed, 1 skipped |
| Skipped test | Manual live NHL smoke test |
| Artifact conformance | 38 passed, 0 failed, 12 skipped |
| Artifact validation | 0 errors, 2 expected publication warnings (`publisher`, `repository`) |

## Layout verification

- 1×1, 1×2, 2×1, 2×2 and 3×2: verified through the actual Macro Deck renderer at native dimensions.
- 3×1: physically verified on the Fire HD 10.
- Latest 2×1 typography refinement: renderer verification at 252×120, not physically swapped on the
  tablet. The live profile is owner-managed and was not temporarily resized for this audit.
- No claim is made that every layout was physically tested on the tablet.

## Companion and interaction checks

On the Fire HD 10, the approved 3×1 single-team widget and the Sports Scoreboard tile were checked for:

- scoreboard click opening Sports Center;
- game row opening Game Center;
- Back and Close returning correctly;
- repeated opening and closing;
- source panels opening and closing for NHL, NBA and Soccer with real provider data.

The latest 2×1 typography was not claimed as physically verified.

## Provider checks

On 2026-12-07:

- NHL: HTTP 200, 4 games.
- NBA: HTTP 200, 4 events.
- MLB: HTTP 200, 0 games (off-season).
- OpenLigaDB: HTTP 200, 306 records.

## Screenshot evidence

The gallery was refreshed on 2026-12-07 from the installed Phase 18.4 build, the local Web Client and
the shipped preview fixture. Each image is labelled **Macro Deck Android App — Fire HD 10**, **Macro
Deck Web Client — Browser** or **Native Macro Deck Renderer — Static Preview Fixture**. Android and
Web Client images are never substituted for one another.

Android app captures:

- `screenshots/android-deck.png` — sanitized deck crop; live and final NHL games from real provider
  data.
- `screenshots/android-team-tile.png` — single-team 3×1 tile.
- `screenshots/android-sports-center.png` — NHL finals-only view with real completed games.
- `screenshots/android-game-center-nhl.png` — NHL Game Center; New Jersey at NY Rangers, Final, 9–2,
  with goals, assists, penalties, periods and timestamps.
- `screenshots/android-game-center-nba.png` — NBA Game Center; Miami at Indiana, Final, with a
  populated scoring timeline and quarter information.
- `screenshots/android-source-panel-nhl.png`, `screenshots/android-source-panel-nba.png` and
  `screenshots/android-source-panel-soccer.png` — real provider panels with endpoints, refresh state,
  disclosures and ODbL attribution.

Web Client captures, in a browser against the local Web Client:

- `screenshots/web-client-deck.png` — the Sports Scoreboard area of the deck; personal weather and
  device tiles are cropped out.
- `screenshots/web-client-team-tile.png` — single-team 3×1 tile as rendered by the Web Client.
- `screenshots/web-client-sports-center.png` — NHL finals-only Sports Center, shown as a floating
  modal over the deck.
- `screenshots/web-client-game-center-nhl.png` — NHL Game Center; New Jersey at NY Rangers, with the
  same goals and penalty as the Android capture.
- `screenshots/web-client-game-center-nba.png` — NBA Game Center; Miami at Indiana, with the same
  scoring timeline as the Android capture.
- `screenshots/web-client-source-nhl.png`, `screenshots/web-client-source-nba.png` and
  `screenshots/web-client-source-soccer.png` — the same provider panels in the Web Client.

Native renderer and artwork:

- `screenshots/renderer-layouts-all-six.png` — all six layouts at the current settings.
- `screenshots/renderer-layouts-1x1-1x2.png` — 1×1 and full 1×2.
- `screenshots/renderer-layouts-2x1-3x1.png` — current 2×1 and 3×1.
- `screenshots/renderer-team-tile-2x1.png`, `screenshots/renderer-team-tile-3x1.png` — individual
  current layouts.
- `screenshots/sport-icons-contact-sheet.png` — current five-symbol set.
- `screenshots/gallery-contact-sheet.png` — full gallery in five sections, with Android/Web
  side-by-side comparisons.

The native renderer images use the saved preview fixture and are layout demonstrations, not live-data
claims. The web profile contains only the 3×1 single-team layout; the other single-team sizes exist in
the native renderer only. MLB was in its off-season and OpenLigaDB had no fixtures on the capture date,
so no populated MLB or Soccer game screenshot is included. The Soccer source panel is real provider
output and shows the ODbL attribution.

## Package integrity

- Package: `release/Sports-Scoreboard-0.1.0.macroDeckPlugin`
- Package SHA-256: `431d9b8cf10936c6dd12a0892cbacdd03f3631dbca9a8992f41d1fb5a42697a5`
- Installed linux-x64 DLL SHA-256: `5714cdccdab52c98c444ee6292d54c31b4ac0df4bdd870e1788fb0b2ec4eaaf2`
- The package-internal DLL and the installed DLL match.
