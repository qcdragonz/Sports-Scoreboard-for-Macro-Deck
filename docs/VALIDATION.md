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

- `screenshots/team-tile-layouts.png` — all six layouts at the current settings.
- `screenshots/team-tile-1x1-1x2.png` — 1×1 and full 1×2.
- `screenshots/team-tile-2x1-before-after.png` — latest 2×1 typography comparison.
- `screenshots/team-tile-2x1-3x1.png` — current 2×1 and 3×1.
- `screenshots/sport-icons-contact-sheet.png` — current five-symbol set.
- `screenshots/deck.png` and `screenshots/team-tile.png` — sanitized deck and tile views.
- `screenshots/sports-center.png`, `screenshots/game-center.png` and the three source panels — current
  dialog views. The Game Center header symbol was refreshed to the current black-puck asset; the
  captured layout and data are otherwise unchanged.

## Package integrity

- Package: `release/Sports-Scoreboard-0.1.0.macroDeckPlugin`
- Package SHA-256: `431d9b8cf10936c6dd12a0892cbacdd03f3631dbca9a8992f41d1fb5a42697a5`
- Installed linux-x64 DLL SHA-256: `5714cdccdab52c98c444ee6292d54c31b4ac0df4bdd870e1788fb0b2ec4eaaf2`
- The package-internal DLL and the installed DLL match.
