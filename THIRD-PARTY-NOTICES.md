# Third-party notices

Sports Scoreboard plugin source code is licensed under the MIT License; see [LICENSE](LICENSE).
This file covers the third-party assemblies that are shipped in the packed plugin artifact. All of
them are licensed under the Apache License, Version 2.0. A copy of that license is in
[LICENSES/Apache-2.0.txt](LICENSES/Apache-2.0.txt).

## Shipped assemblies

| Package | Version | License | Project |
| --- | --- | --- | --- |
| MacroDeck.Localization | 3.1.0 | Apache-2.0 | https://github.com/Macro-Deck-App/Macro-Deck |
| MacroDeck.Plugin.Hosting | 3.1.0 | Apache-2.0 | https://github.com/Macro-Deck-App/Macro-Deck |
| MacroDeck.Plugin.Protocol | 3.1.0 | Apache-2.0 | https://github.com/Macro-Deck-App/Macro-Deck |
| MacroDeck.Plugin.Serilog | 3.1.0 | Apache-2.0 | https://github.com/Macro-Deck-App/Macro-Deck |
| MacroDeck.Sdk | 3.1.0 | Apache-2.0 | https://github.com/Macro-Deck-App/Macro-Deck |
| MacroDeck.Ui | 3.1.0 | Apache-2.0 | https://github.com/Macro-Deck-App/Macro-Deck |
| MacroDeck.Ui.Model | 3.1.0 | Apache-2.0 | https://github.com/Macro-Deck-App/Macro-Deck |
| Serilog | 4.4.0 | Apache-2.0 | https://serilog.net/ |
| Serilog.Extensions.Hosting | 10.0.0 | Apache-2.0 | https://github.com/serilog/serilog-extensions-hosting |
| Serilog.Extensions.Logging | 10.0.0 | Apache-2.0 | https://github.com/serilog/serilog-extensions-logging |

## Build-time-only packages

The following package is used while compiling the plugin but is not included in the packed artifact:

| Package | Version | License | Project |
| --- | --- | --- | --- |
| MacroDeck.Plugin.Analyzers | 3.1.0 | Apache-2.0 | https://github.com/Macro-Deck-App/Macro-Deck |

The `Microsoft.Extensions.*` assemblies are supplied by the .NET and ASP.NET Core shared frameworks at
runtime and are not bundled in this framework-dependent artifact.

## Bundled sport symbols

The plugin bundles five original full-colour symbols, not official league artwork:

| Asset | Meaning | Licence |
| --- | --- | --- |
| `Assets/SportIcons/nhl.svg` / `.png` | Black hockey puck | MIT, original project artwork |
| `Assets/SportIcons/nba.svg` / `.png` | Basketball | MIT, original project artwork |
| `Assets/SportIcons/mlb.svg` / `.png` | Baseball | MIT, original project artwork |
| `Assets/SportIcons/soccer.svg` / `.png` | Soccer ball | MIT, original project artwork |
| `Assets/SportIcons/multisport.svg` / `.png` | Neutral Sports Center trophy | MIT, original project artwork |

The PNG renditions are embedded in the plugin assembly. No official NHL, NBA or MLB logo, team crest,
mascot, provider image or remote image URL is bundled. `Assets/icon.svg` is a provisional plugin icon,
not final branding. See
[docs/ASSET-LICENSES.md](docs/ASSET-LICENSES.md) for the asset sources, generation command and licence
boundary.

## Test-only packages

The following packages are used only by `tests/HockeyLiveScores.Tests`. They are not referenced by the
plugin project and are never included in the packed plugin artifact.

| Package | Version | License | Project |
| --- | --- | --- | --- |
| xunit.v3 | 4.0.4 | Apache-2.0 | https://github.com/xunit/xunit |
| xunit.runner.visualstudio | 4.0.2 | Apache-2.0 | https://github.com/xunit/visualstudio.xunit |
| Microsoft.Testing.Platform | 2.5.3 | MIT | https://github.com/microsoft/testfx |
| Microsoft.Testing.Platform.MSBuild | 2.5.3 | MIT | https://github.com/microsoft/testfx |

## Data sources and data licences

The plugin source code is MIT, but the sports data it retrieves is not covered by that licence.

| Data | Source | Provider | Terms / licence |
| --- | --- | --- | --- |
| NHL | `https://api-web.nhle.com/v1/` | NHL Stats API (official) | NHL copyright/terms |
| NBA | `https://site.api.espn.com/apis/site/v2/sports/basketball/nba/` | ESPN data services (third-party, undocumented) | ESPN/Disney terms; not an official public developer API |
| MLB | `https://statsapi.mlb.com/api/v1/` | MLB Stats API (official) | MLB copyright/terms |
| Soccer | `https://api.openligadb.de/` | OpenLigaDB (ODbL 1.0) | ODbL 1.0 for database data only |

Soccer attribution shown in the Sports Center:

> Data from OpenLigaDB (www.openligadb.de), licensed under ODbL 1.0

OpenLigaDB covers the database data only. Club names, crests, logos and the `TeamIconUrl` images it
references are not licensed under ODbL and are not displayed or redistributed by this plugin.

## Not covered

This notices file does not grant any rights to NHL, NBA, MLB or Soccer data, trademarks, team names,
club crests, team logos, or any other third-party material. The plugin source's MIT license likewise does
not cover those materials.
