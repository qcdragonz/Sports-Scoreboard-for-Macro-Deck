# Asset and data-source licences

Recorded: December 7, 2026. This file covers the artwork bundled with the Sports Scoreboard plugin and
the data-source disclosures shown in the plugin UI. It does not grant rights to any league, team,
provider or third-party mark.

## Bundled sport symbols

The plugin bundles five original full-colour symbols. They are sport identities, not league brands.

| File | Meaning |
| --- | --- |
| `src/HockeyLiveScores/Assets/SportIcons/nhl.svg` | Full-colour black hockey puck |
| `src/HockeyLiveScores/Assets/SportIcons/nba.svg` | Basketball |
| `src/HockeyLiveScores/Assets/SportIcons/mlb.svg` | Baseball |
| `src/HockeyLiveScores/Assets/SportIcons/soccer.svg` | Soccer ball |
| `src/HockeyLiveScores/Assets/SportIcons/multisport.svg` | Neutral trophy for the Sports Center header |

`src/HockeyLiveScores/Assets/icon.svg` is a provisional plugin icon and is not presented as final
branding.

- **Source:** created for this project. The SVGs are the editable originals.
- **Licence:** MIT, the same licence as the plugin source. See [LICENSE](../LICENSE).
- **Runtime files:** the PNG renditions next to each SVG, rendered at 256×256 with
  `rsvg-convert -w 256 -h 256`.
- **Packaging:** the PNGs are embedded in `HockeyLiveScores.dll` and registered through the Macro Deck
  UI resource registry at runtime. No remote image URL, CDN, data URL or external asset is used.
- **Fallback:** if a host cannot register UI resources, or an embedded asset is missing, the plugin
  keeps its text identity and draws no icon. It does not substitute a third-party image.

Recorded SHA-256 values for the bundled files:

| File | SHA-256 |
| --- | --- |
| `nhl.svg` | `660bc2283612b5ace06bdd6b21deb9506879675b7d9c0a5df6ffdddd1b043095` |
| `nhl.png` | `e0d20efaa78c9bcb01d67c3ed074f0b7b028bc022073b3b99ad7f5c9cc608a21` |
| `nba.svg` | `9aedfe3b2311a0a788d256f39a6ab8801237fece045b50d66342a979a2e24d5f` |
| `nba.png` | `f56362942f95088d54cab6d4b801b2ef9e2affe89dc90d3da518dc42227a88b6` |
| `mlb.svg` | `18546efdb87b929d9c39bc8104adb823f445504f9d944e8c9945e85be0c8a7ea` |
| `mlb.png` | `4dc9cc85c4b085232cb2a1eb8f280cc0c78a166dc4482cf7b59ed44f7d08db0c` |
| `soccer.svg` | `21c4c0e4f931b402e34f8f461e8396dd7f7c4afba235295cbc25a6f9e801f390` |
| `soccer.png` | `8d09911b69f3f094b8e0ad1a0d0ad6f11259d7d10ca0591ce90b08865f19e1e6` |
| `multisport.svg` | `560074ec8c385f6c07b25a6d70ed45b529eb3aa63bd6702c80f3c305c90f4a39` |
| `multisport.png` | `3cdfa11a4c3b7bda56c22bf841d7879ee4b618a6e5e005847de27240eaf86997` |

### Why these symbols

No official NHL, NBA or MLB logo artwork is bundled. Public availability, a Wikimedia page, a provider
API image URL or a logo appearing in a data response does not establish redistribution rights. The
plugin therefore uses original full-colour symbols with transparent backgrounds, a consistent visual
weight and no official league mark, team crest or mascot. The five symbols are the black hockey puck,
basketball, baseball, soccer ball and neutral Sports Center trophy.

## Data sources and disclosures

These are the providers used by the existing provider clients. The source view in the plugin shows the
same facts; it does not add a provider request.

| Sport | Provider | Endpoint used | Disclosure |
| --- | --- | --- | --- |
| NHL | NHL Stats API | `https://api-web.nhle.com/v1/` | Official NHL data source. |
| NBA | ESPN data services | `https://site.api.espn.com/apis/site/v2/sports/basketball/nba/` | Third-party ESPN data service; the endpoint is undocumented and is not an official public developer API. |
| MLB | MLB Stats API | `https://statsapi.mlb.com/api/v1/` | Official MLB data source. |
| Soccer | OpenLigaDB | `https://api.openligadb.de/` | OpenLigaDB data source, with the ODbL 1.0 attribution below. |

Soccer attribution shown by the plugin:

> Data from OpenLigaDB (www.openligadb.de), licensed under ODbL 1.0

OpenLigaDB's ODbL licence covers the database data only. Club names, crests, logos, `TeamIconUrl`
images and other artwork are not licensed under ODbL and are not displayed or redistributed by this
plugin. The plugin does not claim endorsement, sponsorship or partnership with any league or provider.

The plugin source code is MIT-licensed; sports data and third-party marks are not covered by that
licence. See [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md) for the wider notices.
