# NFL Feasibility Research

Research date: **December 7, 2026**

This document is informational research, not a roadmap commitment or a promise of NFL support. The
current Sports Scoreboard release supports **NHL, NBA, MLB and Soccer only**. American football
(NFL) is not implemented, is not part of the product interface, and is not in the provider registry
or test matrix.

Prices, plans, terms and endpoints change. Re-verify every provider and license before any future
implementation.

## A. Previous provider investigation

During the original development work, NFL was investigated but deliberately excluded:

- Official NFL-related endpoints tested during development returned **HTTP 401** and required
  credentials/authorization that the project did not have.
- The legacy NFL live-update feed redirected to a destination that was not usable for this plugin.
- ESPN's public endpoints can expose NFL data, but they are **undocumented and may change without
  notice**. The project did not approve an ESPN-based implementation because of stability and
  terms-of-use concerns.
- ESPN is useful for investigating data shapes only. It is **not an approved production provider**
  for this plugin, and this document does not recommend depending on it.

No NFL provider code or configuration was added to the release as a result of this research.

## B. TheSportsDB — promising basic scoreboard candidate

- Website: https://www.thesportsdb.com/
- API documentation: https://api.thesportsdb.com/docs_api_data
- Pricing: https://api.thesportsdb.com/pricing

### Verified information

- NFL league ID: **`4391`**.
- American Football livescore data includes event ID, home/away team IDs and names, scores,
  progress and event date.
- The documented status vocabulary includes **NS, Q1, Q2, Q3, Q4, OT, HT, FT, AOT, CANC and PST**.
- The API documentation describes live progress and final-score information.
- Current advertised plans:
  - **Single Developer:** **$9 USD/month**, including two-minute livescores for NFL and the other
    supported major sports.
  - **Small Business:** **$20 USD/month**.

### Caveats

- Free API access has endpoint limitations and is **not equivalent** to the full premium API.
- The current terms distinguish personal non-commercial apps from commercial apps.
- The published application must use the appropriate paid subscription.
- Subscribing to the API does **not** automatically grant rights to third-party team logos or
  artwork. No logos should be bundled or redistributed without separate permission.
- The public community-plugin use case and API-key distribution model need **explicit confirmation
  from TheSportsDB** before implementation. A premium key must not be embedded in public source code
  or a distributed plugin.
- The documentation describes `strProgress`, but it also contains caveats about pre-game and
  overtime handling. Live-state, clock, overtime and historical completeness would need validation
  against real responses before implementation.

### Assessment

Promising candidate for schedules, basic scores, team names and status. Rich play-by-play / Game
Center suitability is **not yet established**.

## C. SportStatsAPI — richer but expensive

- NFL API: https://sportstatsapi.com/nfl-api/
- Terms: https://sportstatsapi.com/legal/terms/

### Documented capabilities

- NFL schedules and results.
- Live scores and quarter scores.
- Overtime status and scoring plays.
- Detailed box scores.
- Player statistics.
- Down, distance, yard line and play-by-play.
- Standings and injury information.

### Pricing and limitations verified during research

- **Free API:** 100 requests per day, non-commercial use, visible attribution, data potentially up
  to 15 minutes old.
- From **January 1, 2027**, free access is reduced to **30 requests per day** and **no live scores**.
- **Full American football plan:** **$79 USD/month**.
- API keys must not be placed in public code and must not be shared, transferred or lent to others
  under the provider's terms.

### Assessment

Technically capable of supporting a rich NFL Game Center. However, its subscription cost and key
restrictions make it a poor default choice for a freely distributed community plugin.

## D. Other options

- **nflverse:** useful historical and research datasets, not a replacement for a reliable real-time
  public scoreboard feed.
- **ESPN:** useful for investigating data shapes, but unofficial, undocumented and not an approved
  production dependency.
- **Official NFL feeds:** potentially authoritative, but credentials and licensing would need to be
  obtained.

## Feasibility assessment

These are engineering estimates, not proof that any provider has granted the required rights.

| Capability | Feasibility | Conditions |
| --- | --- | --- |
| NFL team catalogue | High | Stable team identifiers/catalogue |
| Upcoming schedule | High | Approved provider |
| Final scores | High | Approved provider |
| Live scores and quarter status | High | Suitable live data plan |
| Overtime and clock handling | Medium | Validate provider responses |
| Team-focused schedule | High | Schedule and team endpoint support |
| Quarter-by-quarter scores | High | Provider field availability |
| Down/distance and possession | Medium | Richer licensed data required |
| Full play-by-play Game Center | Medium | SportStatsAPI or equivalent |
| Public community distribution | Unresolved | API-key and subscription rights |

## Required decisions before any future NFL implementation

A future maintainer must resolve all of these:

1. Which provider is approved?
2. Does its licence permit a free community-distributed plugin?
3. Who owns and pays for the API subscription?
4. Can each user supply their own key, or is a properly licensed shared backend required?
5. How will keys be protected?
6. What data freshness is acceptable?
7. Which NFL Game Center features are actually required?
8. What happens when the provider is unavailable?

Do not assume the original creator will subscribe, host a proxy, distribute a key, maintain a
backend or provide ongoing support.

## Ownership and maintenance boundary

- The current release is provided **as-is**.
- NFL is **not included**.
- NFL is **not a promised feature** and is not under active development.
- The provider research in this document is **informational only**.
- Any future NFL implementation is the responsibility of whoever adopts and maintains the project.

This document does not create an ongoing support obligation for the original contributor.
