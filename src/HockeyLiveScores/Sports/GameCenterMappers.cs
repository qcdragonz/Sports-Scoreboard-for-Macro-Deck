using System.Globalization;
using HockeyLiveScores.Mlb.Models;
using HockeyLiveScores.Nba.Models;
using HockeyLiveScores.Nhl.Models;
using HockeyLiveScores.Soccer.Models;

namespace HockeyLiveScores.Sports;

/// <summary>
/// Provider-to-timeline mapping. Every mapper uses only fields the provider actually supplied; a
/// missing player, assist, minute or score becomes an explicit "not provided" state, never an invented
/// value. No provider artwork is copied into the UI.
/// </summary>
internal static class GameCenterMappers
{
    private const string ImagesNote = "No licensed player or team artwork is used.";

    public static GameCenterSnapshot MapNhl(
        NhlPlayByPlayResponse response,
        SportGame? game,
        DateTimeOffset observedAtUtc)
    {
        var roster = new Dictionary<long, string>();
        foreach (var spot in response.RosterSpots ?? [])
        {
            if (spot.PlayerId is { } id)
            {
                roster[id] = PlayerName(spot.FirstName?.Default, spot.LastName?.Default)
                    ?? $"Player {id.ToString(CultureInfo.InvariantCulture)}";
            }
        }

        var awayAbbreviation = Clean(response.AwayTeam?.Abbreviation) ?? game?.AwayAbbreviation;
        var homeAbbreviation = Clean(response.HomeTeam?.Abbreviation) ?? game?.HomeAbbreviation;
        var awayName = TeamName(response.AwayTeam) ?? game?.AwayName ?? awayAbbreviation;
        var homeName = TeamName(response.HomeTeam) ?? game?.HomeName ?? homeAbbreviation;

        var events = new List<GameCenterEvent>();
        var index = 0;
        foreach (var play in response.Plays ?? [])
        {
            index++;
            var details = play.Details;
            var sortOrder = play.SortOrder ?? play.EventId ?? index;
            var period = PeriodLabel(play.PeriodDescriptor?.Number, play.PeriodDescriptor?.PeriodType);
            var isHomeTeam = details?.EventOwnerTeamId is { } owner
                && owner == response.HomeTeam?.Id;

            if (string.Equals(play.TypeDescriptionKey, "goal", StringComparison.Ordinal))
            {
                var eventType = GoalType(
                    play.SituationCode,
                    isHomeTeam,
                    play.PeriodDescriptor?.PeriodType);
                events.Add(new GameCenterEvent
                {
                    EventId = $"goal-{play.EventId?.ToString(CultureInfo.InvariantCulture) ?? index.ToString(CultureInfo.InvariantCulture)}",
                    Order = sortOrder,
                    Team = isHomeTeam ? homeAbbreviation : awayAbbreviation,
                    Player = Player(roster, details?.ScoringPlayerId) ?? "Scorer not provided",
                    PrimaryAssist = Player(roster, details?.Assist1PlayerId),
                    SecondaryAssist = Player(roster, details?.Assist2PlayerId),
                    Period = period,
                    Clock = Clean(play.TimeInPeriod),
                    ScoreAfter = Score(details?.AwayScore, details?.HomeScore),
                    EventType = eventType,
                    Details = [],
                });
            }
            else if (string.Equals(play.TypeDescriptionKey, "penalty", StringComparison.Ordinal))
            {
                var duration = details?.Duration is { } minutes
                    ? string.Create(CultureInfo.InvariantCulture, $"{minutes} min")
                    : null;
                var committed = Player(roster, details?.CommittedByPlayerId) ?? "Player not provided";
                var drawn = Player(roster, details?.DrawnByPlayerId);
                events.Add(new GameCenterEvent
                {
                    EventId = $"penalty-{play.EventId?.ToString(CultureInfo.InvariantCulture) ?? index.ToString(CultureInfo.InvariantCulture)}",
                    Order = sortOrder,
                    Kind = GameCenterEventKind.Penalty,
                    IsScoring = false,
                    Team = isHomeTeam ? homeAbbreviation : awayAbbreviation,
                    Player = committed,
                    Period = period,
                    Clock = Clean(play.TimeInPeriod),
                    EventType = "Penalty",
                    Description = Join(
                        Clean(details?.DescriptionKey),
                        duration),
                    Details =
                    [
                        new GameCenterDetail("Drawn by", drawn ?? "Not provided"),
                        new GameCenterDetail("Duration", duration ?? "Not provided"),
                    ],
                });
            }
        }

        var ordered = events
            .OrderBy(item => item.Order)
            .ThenBy(item => item.EventId, StringComparer.Ordinal)
            .ToList();
        var lastGoal = (response.Plays ?? [])
            .Where(play => string.Equals(play.TypeDescriptionKey, "goal", StringComparison.Ordinal))
            .LastOrDefault();
        var newest = ordered.LastOrDefault(item => item.IsScoring) ?? ordered.LastOrDefault();
        var (isLive, isFinal, isScheduled) = State(game, response.GameState, null);

        return new GameCenterSnapshot
        {
            GameKey = response.GameId?.ToString(CultureInfo.InvariantCulture)
                ?? game?.GameKey
                ?? string.Empty,
            SportId = SportsIds.Nhl,
            AwayName = awayName,
            HomeName = homeName,
            AwayAbbreviation = awayAbbreviation,
            HomeAbbreviation = homeAbbreviation,
            AwayScore = lastGoal?.Details?.AwayScore ?? game?.AwayScore,
            HomeScore = lastGoal?.Details?.HomeScore ?? game?.HomeScore,
            StatusLine = game?.StatusLine ?? (isFinal ? "Final" : isLive ? "Live" : "Scheduled"),
            StatusText = game?.StatusText,
            IsLive = isLive,
            IsFinal = isFinal,
            IsScheduled = isScheduled,
            Period = game?.Period ?? PeriodLabel(lastGoal?.PeriodDescriptor?.Number, lastGoal?.PeriodDescriptor?.PeriodType),
            Clock = game?.Clock ?? Clean(lastGoal?.TimeInPeriod),
            Status = GameCenterStatus.Ok,
            ObservedAtUtc = observedAtUtc,
            Events = ordered,
            NewestEventId = newest?.EventId,
            Notes = [ImagesNote],
            Attribution = "NHL data via api-web.nhle.com",
        };
    }

    public static GameCenterSnapshot MapNba(
        NbaSummaryResponse response,
        SportGame? game,
        DateTimeOffset observedAtUtc)
    {
        var athletes = new Dictionary<string, string>(StringComparer.Ordinal);
        var teams = new Dictionary<string, NbaBoxscoreTeamInfo>(StringComparer.Ordinal);
        var stats = new List<GameCenterStat>();
        var statIndex = 0;

        var headerCompetition = response.Header?.Competitions?.FirstOrDefault();
        var headerAway = headerCompetition?.Competitors?.FirstOrDefault(competitor =>
            string.Equals(competitor.HomeAway, "away", StringComparison.OrdinalIgnoreCase));
        var headerHome = headerCompetition?.Competitors?.FirstOrDefault(competitor =>
            string.Equals(competitor.HomeAway, "home", StringComparison.OrdinalIgnoreCase));
        var providerState = Clean(headerCompetition?.Status?.Type?.State)?.ToLowerInvariant();
        var providerDescription = Clean(headerCompetition?.Status?.Type?.Description);
        var providerDetail = Clean(headerCompetition?.Status?.Type?.Detail);

        var awayAbbreviation = game?.AwayAbbreviation
            ?? Clean(headerAway?.Team?.Abbreviation)
            ?? "TBD";
        var homeAbbreviation = game?.HomeAbbreviation
            ?? Clean(headerHome?.Team?.Abbreviation)
            ?? "TBD";
        var awayName = game?.AwayName
            ?? Clean(headerAway?.Team?.DisplayName)
            ?? CanonicalTeamName(awayAbbreviation)
            ?? awayAbbreviation;
        var homeName = game?.HomeName
            ?? Clean(headerHome?.Team?.DisplayName)
            ?? CanonicalTeamName(homeAbbreviation)
            ?? homeAbbreviation;

        foreach (var team in response.Boxscore?.Players ?? [])
        {
            var info = team.Team;
            if (!string.IsNullOrWhiteSpace(info?.Id) && info is not null)
            {
                teams[info.Id] = info;
            }

            var playerStats = new List<(int Points, GameCenterStat Stat)>();
            foreach (var table in team.Statistics ?? [])
            {
                var keys = table.Keys ?? [];
                var points = IndexOf(keys, "points");
                var rebounds = IndexOf(keys, "rebounds");
                var assists = IndexOf(keys, "assists");
                var steals = IndexOf(keys, "steals");
                var blocks = IndexOf(keys, "blocks");
                var minutes = IndexOf(keys, "minutes");

                if (table.Totals is { Count: > 0 } totals)
                {
                    var totalsLine = BuildStatLine(totals, points, rebounds, assists, steals, blocks, minutes);
                    if (totalsLine is not null)
                    {
                        stats.Add(new GameCenterStat
                        {
                            Key = $"n{statIndex++}",
                            Team = info?.Abbreviation,
                            Line = $"Team: {totalsLine}",
                        });
                    }
                }

                foreach (var athlete in table.Athletes ?? [])
                {
                    if (athlete.DidNotPlay == true || athlete.Stats is not { Count: > 0 } values)
                    {
                        continue;
                    }

                    var name = Clean(athlete.Athlete?.DisplayName);
                    if (name is null)
                    {
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(athlete.Athlete?.Id))
                    {
                        athletes[athlete.Athlete.Id] = name;
                    }

                    var line = BuildStatLine(values, points, rebounds, assists, steals, blocks, minutes);
                    if (line is null)
                    {
                        continue;
                    }

                    var pointsValue = points >= 0
                        && points < values.Count
                        && int.TryParse(values[points], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedPoints)
                            ? parsedPoints
                            : 0;
                    playerStats.Add((pointsValue, new GameCenterStat
                    {
                        Key = $"n{statIndex++}",
                        Team = info?.Abbreviation,
                        Player = name,
                        Line = line,
                    }));
                }
            }

            foreach (var entry in playerStats.OrderByDescending(item => item.Points).Take(5))
            {
                stats.Add(entry.Stat);
            }
        }

        var events = new List<GameCenterEvent>();
        var index = 0;
        foreach (var play in response.Plays ?? [])
        {
            index++;
            if (play.ScoringPlay != true)
            {
                continue;
            }

            var sequence = int.TryParse(
                play.SequenceNumber,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed)
                ? parsed
                : index;
            var scoreValue = play.ScoreValue;
            var eventType = scoreValue switch
            {
                3 => "3-pointer",
                1 => "Free throw",
                2 => "2-pointer",
                _ => Clean(play.Type?.Text) ?? "Score",
            };

            var team = play.Team?.Id is { } teamId && teams.TryGetValue(teamId, out var teamInfo)
                ? teamInfo.Abbreviation
                : null;

            events.Add(new GameCenterEvent
            {
                EventId = $"play-{play.Id ?? play.SequenceNumber ?? index.ToString(CultureInfo.InvariantCulture)}",
                Order = sequence,
                Team = team,
                Player = Participant(athletes, play, 0) ?? ScorerFromText(play.Text) ?? "Scorer not provided",
                PrimaryAssist = Assist(athletes, play),
                Period = Clean(play.Period?.DisplayValue),
                Clock = Clean(play.Clock?.DisplayValue),
                ScoreAfter = Score(play.AwayScore, play.HomeScore),
                EventType = eventType,
                Description = Clean(play.Text),
                Details = scoreValue is { } pointsValue
                    ? [new GameCenterDetail("Points", pointsValue.ToString(CultureInfo.InvariantCulture))]
                    : [],
            });
        }

        var ordered = events
            .OrderBy(item => item.Order)
            .ThenBy(item => item.EventId, StringComparer.Ordinal)
            .ToList();
        var lastScore = (response.Plays ?? [])
            .Where(play => play.ScoringPlay == true)
            .LastOrDefault();
        var newest = ordered.LastOrDefault();
        var (isLive, isFinal, isScheduled) = NbaState(game, providerState);
        var statusLine = NbaStatusLine(
            game,
            providerState,
            providerDescription,
            providerDetail,
            isLive,
            isFinal,
            isScheduled);
        var statusText = NbaStatusText(
            game,
            providerDescription,
            isLive,
            isFinal,
            isScheduled);

        return new GameCenterSnapshot
        {
            GameKey = game?.GameKey ?? Clean(response.Header?.Id) ?? string.Empty,
            SportId = SportsIds.Nba,
            AwayName = awayName,
            HomeName = homeName,
            AwayAbbreviation = awayAbbreviation,
            HomeAbbreviation = homeAbbreviation,
            AwayScore = isScheduled
                ? null
                : lastScore?.AwayScore ?? ParseInteger(headerAway?.Score) ?? game?.AwayScore,
            HomeScore = isScheduled
                ? null
                : lastScore?.HomeScore ?? ParseInteger(headerHome?.Score) ?? game?.HomeScore,
            StatusLine = statusLine,
            StatusText = statusText,
            IsLive = isLive,
            IsFinal = isFinal,
            IsScheduled = isScheduled,
            Period = game?.Period ?? Clean(lastScore?.Period?.DisplayValue),
            Clock = game?.Clock ?? Clean(lastScore?.Clock?.DisplayValue),
            Status = GameCenterStatus.Ok,
            ObservedAtUtc = observedAtUtc,
            Events = ordered,
            Stats = stats,
            NewestEventId = newest?.EventId,
            Notes =
            [
                ImagesNote,
                "NBA play-by-play and box-score data come from ESPN's undocumented endpoint.",
            ],
            Attribution = "NBA data via ESPN (undocumented, unsupported)",
        };
    }

    public static GameCenterSnapshot MapMlb(
        MlbFeedResponse response,
        SportGame? game,
        DateTimeOffset observedAtUtc)
    {
        var away = response.GameData?.Teams?.Away?.Team;
        var home = response.GameData?.Teams?.Home?.Team;
        var awayAbbreviation = Clean(away?.Abbreviation) ?? game?.AwayAbbreviation;
        var homeAbbreviation = Clean(home?.Abbreviation) ?? game?.HomeAbbreviation;
        var awayName = Clean(away?.Name) ?? game?.AwayName ?? awayAbbreviation;
        var homeName = Clean(home?.Name) ?? game?.HomeName ?? homeAbbreviation;

        var events = new List<GameCenterEvent>();
        var index = 0;
        foreach (var play in response.LiveData?.Plays?.AllPlays ?? [])
        {
            index++;
            if (play.About?.IsScoringPlay != true || play.Result is null)
            {
                continue;
            }

            var atBat = play.About.AtBatIndex ?? index;
            var inning = play.About.Inning;
            var half = play.About.IsTopInning == true ? "Top" : "Bottom";
            var runners = (play.Runners ?? [])
                .Where(runner => string.Equals(runner.Movement?.End, "score", StringComparison.Ordinal))
                .Select(runner => Clean(runner.Details?.Runner?.FullName))
                .Where(name => name is not null)
                .ToList();
            var batter = Clean(play.Matchup?.Batter?.FullName);
            var pitcher = Clean(play.Matchup?.Pitcher?.FullName);

            var details = new List<GameCenterDetail>();
            if (batter is not null)
            {
                details.Add(new GameCenterDetail("Batter", batter));
            }

            if (play.Result.Rbi is { } rbi)
            {
                details.Add(new GameCenterDetail("RBI", rbi.ToString(CultureInfo.InvariantCulture)));
            }

            if (pitcher is not null)
            {
                details.Add(new GameCenterDetail("Pitcher", pitcher));
            }

            if (play.Count?.Outs is { } outs)
            {
                details.Add(new GameCenterDetail("Outs", outs.ToString(CultureInfo.InvariantCulture)));
            }

            if (runners.Count > 0)
            {
                details.Add(new GameCenterDetail("Runner(s) scored", string.Join(", ", runners)));
            }

            events.Add(new GameCenterEvent
            {
                EventId = $"atbat-{atBat.ToString(CultureInfo.InvariantCulture)}",
                Order = atBat,
                Team = play.About.IsTopInning == true ? awayAbbreviation : homeAbbreviation,
                Player = batter ?? runners.FirstOrDefault() ?? "Batter not provided",
                Period = inning is null ? null : $"{half} {Ordinal(inning.Value)}",
                ScoreAfter = Score(play.Result.AwayScore, play.Result.HomeScore),
                EventType = Clean(play.Result.Event) ?? "Scoring play",
                Description = Clean(play.Result.Description),
                Details = details,
            });
        }

        var ordered = events
            .OrderBy(item => item.Order)
            .ThenBy(item => item.EventId, StringComparer.Ordinal)
            .ToList();
        var newest = ordered.LastOrDefault();
        var (isLive, isFinal, isScheduled) = State(game, response.GameData?.Status?.AbstractGameState, null);
        var linescore = response.LiveData?.Linescore;
        var statsList = new List<GameCenterStat>();
        var statIndex = 0;

        if (linescore?.Teams?.Away is { } awayLine)
        {
            statsList.Add(new GameCenterStat
            {
                Key = $"m{statIndex++}",
                Team = awayAbbreviation,
                Line = LineScore(awayName ?? awayAbbreviation ?? "Away", awayLine),
            });
        }

        if (linescore?.Teams?.Home is { } homeLine)
        {
            statsList.Add(new GameCenterStat
            {
                Key = $"m{statIndex++}",
                Team = homeAbbreviation,
                Line = LineScore(homeName ?? homeAbbreviation ?? "Home", homeLine),
            });
        }

        var decisions = response.LiveData?.Decisions;
        if (Clean(decisions?.Winner?.FullName) is { } winner)
        {
            statsList.Add(new GameCenterStat { Key = $"m{statIndex++}", Line = $"W: {winner}" });
        }

        if (Clean(decisions?.Loser?.FullName) is { } loser)
        {
            statsList.Add(new GameCenterStat { Key = $"m{statIndex++}", Line = $"L: {loser}" });
        }

        if (Clean(decisions?.Save?.FullName) is { } save)
        {
            statsList.Add(new GameCenterStat { Key = $"m{statIndex++}", Line = $"SV: {save}" });
        }

        return new GameCenterSnapshot
        {
            GameKey = game?.GameKey ?? (response.GamePk?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
            SportId = SportsIds.Mlb,
            AwayName = awayName,
            HomeName = homeName,
            AwayAbbreviation = awayAbbreviation,
            HomeAbbreviation = homeAbbreviation,
            AwayScore = linescore?.Teams?.Away?.Runs ?? game?.AwayScore,
            HomeScore = linescore?.Teams?.Home?.Runs ?? game?.HomeScore,
            StatusLine = game?.StatusLine ?? Clean(response.GameData?.Status?.DetailedState)
                ?? (isFinal ? "Final" : isLive ? "Live" : "Scheduled"),
            StatusText = game?.StatusText,
            IsLive = isLive,
            IsFinal = isFinal,
            IsScheduled = isScheduled,
            Period = game?.Period ?? InningLabel(linescore),
            Clock = game?.Clock,
            Status = GameCenterStatus.Ok,
            ObservedAtUtc = observedAtUtc,
            Events = ordered,
            Stats = statsList,
            NewestEventId = newest?.EventId,
            Notes =
            [
                "Baseball does not provide hockey-style assists; none are shown.",
                ImagesNote,
            ],
            Attribution = "MLB data via statsapi.mlb.com",
        };
    }

    public static GameCenterSnapshot MapSoccer(
        SoccerMatchDto match,
        SportGame? game,
        DateTimeOffset observedAtUtc)
    {
        var home = match.Team1;
        var away = match.Team2;
        var homeName = Clean(home?.TeamName) ?? game?.HomeName ?? "Home";
        var awayName = Clean(away?.TeamName) ?? game?.AwayName ?? "Away";
        var homeAbbreviation = Clean(home?.ShortName) ?? Clean(home?.Tla) ?? homeName;
        var awayAbbreviation = Clean(away?.ShortName) ?? Clean(away?.Tla) ?? awayName;

        var events = new List<GameCenterEvent>();
        var index = 0;
        foreach (var goal in match.Goals ?? [])
        {
            index++;
            var minute = goal.MatchMinute;
            var order = (minute ?? 9999) * 100 + index;
            var scoringHome = goal.ScoringTeamId is { } scoringTeam && scoringTeam == home?.TeamId;
            var type = GoalType(goal);

            events.Add(new GameCenterEvent
            {
                EventId = $"goal-{goal.GoalId?.ToString(CultureInfo.InvariantCulture) ?? index.ToString(CultureInfo.InvariantCulture)}",
                Order = order,
                Team = scoringHome ? homeAbbreviation : awayAbbreviation,
                Player = Clean(goal.GoalGetterName) ?? "Scorer not provided",
                Period = minute is null
                    ? "Minute not provided"
                    : goal.IsOvertime == true
                        ? string.Create(CultureInfo.InvariantCulture, $"Extra time · {minute}'")
                        : string.Create(CultureInfo.InvariantCulture, $"{minute}'"),
                ScoreAfter = Score(goal.ScoreTeam1, goal.ScoreTeam2),
                EventType = type,
                Description = Clean(goal.Comment),
                Details =
                [
                    new GameCenterDetail("Assist", "Not provided by OpenLigaDB"),
                ],
            });
        }

        var ordered = events
            .OrderBy(item => item.Order)
            .ThenBy(item => item.EventId, StringComparer.Ordinal)
            .ToList();
        var newest = ordered.LastOrDefault();
        var final = match.MatchIsFinished == true || game?.IsFinal == true;
        var scheduled = !final && IsFuture(match.MatchDateTimeUtc, observedAtUtc);
        var live = !final && !scheduled;

        var stats = new List<GameCenterStat>();
        var statIndex = 0;
        foreach (var result in match.MatchResults ?? [])
        {
            var label = result.ResultTypeKind switch
            {
                "HalfTime" => "Half time",
                "After90Minutes" => "Full time",
                "AfterExtraTime" => "After extra time",
                "AfterPenalties" => "Penalties",
                _ => null,
            };
            if (label is not null)
            {
                stats.Add(new GameCenterStat
                {
                    Key = $"s{statIndex++}",
                    Line = $"{label}: {Score(result.PointsTeam1, result.PointsTeam2)}",
                });
            }
        }

        var fullTime = (match.MatchResults ?? [])
            .FirstOrDefault(result => string.Equals(
                result.ResultTypeKind,
                "After90Minutes",
                StringComparison.Ordinal));
        var lastGoal = (match.Goals ?? []).LastOrDefault();

        return new GameCenterSnapshot
        {
            GameKey = game?.GameKey ?? match.MatchId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            SportId = SportsIds.Soccer,
            AwayName = awayName,
            HomeName = homeName,
            AwayAbbreviation = awayAbbreviation,
            HomeAbbreviation = homeAbbreviation,
            AwayScore = lastGoal?.ScoreTeam2 ?? fullTime?.PointsTeam2 ?? game?.AwayScore,
            HomeScore = lastGoal?.ScoreTeam1 ?? fullTime?.PointsTeam1 ?? game?.HomeScore,
            StatusLine = game?.StatusLine ?? (final ? "Final" : scheduled ? "Scheduled" : "In progress"),
            StatusText = game?.StatusText,
            IsLive = live || game?.IsLive == true || game?.IsInProgress == true,
            IsFinal = final,
            IsScheduled = scheduled,
            Period = game?.Period,
            Clock = game?.Clock,
            Status = GameCenterStatus.Ok,
            ObservedAtUtc = observedAtUtc,
            Events = ordered,
            Stats = stats,
            NewestEventId = newest?.EventId,
            Notes =
            [
                "OpenLigaDB does not provide assists, cards or substitutions for this match; those are shown as unavailable rather than invented.",
                ImagesNote,
            ],
            Attribution = "Data from OpenLigaDB (www.openligadb.de), licensed under ODbL 1.0",
        };
    }

    private static string? GoalType(SoccerGoalDto goal)
    {
        var tags = new List<string>(3);
        if (goal.IsPenalty == true)
        {
            tags.Add("Penalty");
        }

        if (goal.IsOwnGoal == true)
        {
            tags.Add("Own goal");
        }

        if (goal.IsOvertime == true)
        {
            tags.Add("Extra time");
        }

        return tags.Count == 0 ? "Goal" : string.Join(" · ", tags);
    }

    private static string GoalType(string? situationCode, bool isHomeTeam, string? periodType)
    {
        var tags = new List<string>(3);
        if (string.Equals(periodType, "OT", StringComparison.OrdinalIgnoreCase))
        {
            tags.Add("Overtime");
        }
        else if (string.Equals(periodType, "SO", StringComparison.OrdinalIgnoreCase))
        {
            tags.Add("Shootout");
        }

        var strength = Strength(situationCode, isHomeTeam);
        if (strength is not null)
        {
            tags.Add(strength);
        }

        return tags.Count == 0 ? "Goal" : string.Join(" · ", tags);
    }

    private static string? Strength(string? situationCode, bool isHomeTeam)
    {
        if (situationCode is not { Length: 4 })
        {
            return null;
        }

        if (!char.IsAsciiDigit(situationCode[1]) || !char.IsAsciiDigit(situationCode[2]))
        {
            return null;
        }

        var awaySkaters = situationCode[1] - '0';
        var homeSkaters = situationCode[2] - '0';
        var own = isHomeTeam ? homeSkaters : awaySkaters;
        var opponent = isHomeTeam ? awaySkaters : homeSkaters;

        if (own > opponent)
        {
            return "Power play";
        }

        if (own < opponent)
        {
            return "Short-handed";
        }

        var opponentGoalie = isHomeTeam ? situationCode[0] : situationCode[3];
        return opponentGoalie == '0' ? "Empty net" : null;
    }

    private static (bool IsLive, bool IsFinal, bool IsScheduled) State(
        SportGame? game,
        string? gameState,
        string? abstractState)
    {
        if (game is not null)
        {
            return (game.IsLive, game.IsFinal, game.IsScheduled);
        }

        var final = string.Equals(gameState, "FINAL", StringComparison.OrdinalIgnoreCase)
            || string.Equals(gameState, "OFF", StringComparison.OrdinalIgnoreCase)
            || string.Equals(abstractState, "Final", StringComparison.OrdinalIgnoreCase);
        var live = string.Equals(gameState, "LIVE", StringComparison.OrdinalIgnoreCase)
            || string.Equals(gameState, "CRIT", StringComparison.OrdinalIgnoreCase)
            || string.Equals(abstractState, "Live", StringComparison.OrdinalIgnoreCase);
        return (live && !final, final, !live && !final);
    }

    /// <summary>
    /// NBA statuses use ESPN's state vocabulary (<c>pre</c>/<c>in</c>/<c>post</c>). The summary
    /// header is authoritative even when the selected game is not in today's daily scoreboard.
    /// </summary>
    private static (bool IsLive, bool IsFinal, bool IsScheduled) NbaState(
        SportGame? game,
        string? providerState)
    {
        switch (providerState)
        {
            case "post":
                return (false, true, false);
            case "in":
                return (true, false, false);
            case "pre":
                return (false, false, true);
        }

        return game is not null
            ? (game.IsLive, game.IsFinal, game.IsScheduled)
            : (false, false, true);
    }

    private static string NbaStatusLine(
        SportGame? game,
        string? providerState,
        string? description,
        string? detail,
        bool isLive,
        bool isFinal,
        bool isScheduled)
    {
        if (isFinal)
        {
            var combined = $"{description} {detail}".ToUpperInvariant();
            return combined.Contains("OT", StringComparison.Ordinal)
                || combined.Contains("OVERTIME", StringComparison.Ordinal)
                    ? "Final (OT)"
                    : "Final";
        }

        if (isLive)
        {
            if (game is { IsLive: true } && !string.IsNullOrWhiteSpace(game.StatusLine))
            {
                return game.StatusLine;
            }

            if (!string.IsNullOrWhiteSpace(detail))
            {
                return $"Live {detail}";
            }

            return "Live";
        }

        if (isScheduled)
        {
            if (!string.IsNullOrWhiteSpace(description)
                && !string.Equals(description, "Scheduled", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(description, "STATUS_SCHEDULED", StringComparison.OrdinalIgnoreCase))
            {
                return description;
            }

            return game is { IsScheduled: true } && !string.IsNullOrWhiteSpace(game.StatusLine)
                ? game.StatusLine
                : "Scheduled";
        }

        return game?.StatusLine
            ?? detail
            ?? description
            ?? (string.Equals(providerState, "pre", StringComparison.OrdinalIgnoreCase)
                ? "Scheduled"
                : "Unknown");
    }

    private static string? NbaStatusText(
        SportGame? game,
        string? description,
        bool isLive,
        bool isFinal,
        bool isScheduled)
    {
        if (isFinal)
        {
            return "Final";
        }

        if (isLive)
        {
            return "Live";
        }

        if (isScheduled)
        {
            return string.IsNullOrWhiteSpace(description)
                || string.Equals(description, "Scheduled", StringComparison.OrdinalIgnoreCase)
                || string.Equals(description, "STATUS_SCHEDULED", StringComparison.OrdinalIgnoreCase)
                    ? "Scheduled"
                    : description;
        }

        return game?.StatusText ?? description;
    }

    private static int? ParseInteger(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;

    private static string? CanonicalTeamName(string? abbreviation)
    {
        if (string.IsNullOrWhiteSpace(abbreviation)
            || !NbaTeamCatalog.TryNormalize(abbreviation, out var normalized))
        {
            return null;
        }

        return NbaTeamCatalog.All
            .FirstOrDefault(team => string.Equals(team.Abbreviation, normalized, StringComparison.Ordinal))
            ?.Name;
    }

    private static string? Participant(
        IReadOnlyDictionary<string, string> athletes,
        NbaPlay play,
        int index)
    {
        var id = play.Participants is { Count: > 0 } participants
            && participants.Count > index
                ? participants[index]?.Athlete?.Id
                : null;
        return id is not null && athletes.TryGetValue(id, out var name) ? name : null;
    }

    private static string? Assist(
        IReadOnlyDictionary<string, string> athletes,
        NbaPlay play)
    {
        if (play.Text?.Contains(" assists", StringComparison.OrdinalIgnoreCase) != true)
        {
            return null;
        }

        return Participant(athletes, play, 1);
    }

    private static string? ScorerFromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var marker = text.IndexOf(" makes ", StringComparison.OrdinalIgnoreCase);
        return marker > 0 ? text[..marker].Trim() : null;
    }

    private static string? Player(Dictionary<long, string> roster, long? id) =>
        id is { } playerId && roster.TryGetValue(playerId, out var name) ? name : null;

    private static string? PlayerName(string? first, string? last)
    {
        var value = Join(Clean(first), Clean(last));
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? TeamName(NhlTeam? team)
    {
        if (team is null)
        {
            return null;
        }

        var value = Join(Clean(team.PlaceName?.Default), Clean(team.CommonName?.Default));
        return string.IsNullOrWhiteSpace(value) ? Clean(team.Abbreviation) : value;
    }

    private static int IndexOf(List<string> values, string key)
    {
        for (var index = 0; index < values.Count; index++)
        {
            if (string.Equals(values[index], key, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private static string? BuildStatLine(
        List<string> values,
        int points,
        int rebounds,
        int assists,
        int steals,
        int blocks,
        int minutes)
    {
        var parts = new List<string>(6);
        Add("MIN", minutes);
        Add("PTS", points);
        Add("REB", rebounds);
        Add("AST", assists);
        Add("STL", steals);
        Add("BLK", blocks);
        return parts.Count == 0 ? null : string.Join(" · ", parts);

        void Add(string label, int index)
        {
            if (index >= 0 && index < values.Count && !string.IsNullOrWhiteSpace(values[index]))
            {
                parts.Add($"{values[index]} {label}");
            }
        }
    }

    private static string LineScore(string name, MlbLineTeam line) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{name}: {line.Runs ?? 0} R · {line.Hits ?? 0} H · {line.Errors ?? 0} E");

    private static string? InningLabel(MlbLinescore? linescore)
    {
        if (linescore?.InningState is not { } state)
        {
            return null;
        }

        var half = linescore.IsTopInning == true ? "Top" : "Bottom";
        return linescore.CurrentInning is { } inning
            ? $"{half} {Ordinal(inning)}"
            : state;
    }

    private static bool IsFuture(string? value, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return DateTimeOffset.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var parsed)
            && parsed > now;
    }

    private static string? PeriodLabel(int? number, string? periodType)
    {
        if (string.Equals(periodType, "OT", StringComparison.OrdinalIgnoreCase))
        {
            return "Overtime";
        }

        if (string.Equals(periodType, "SO", StringComparison.OrdinalIgnoreCase))
        {
            return "Shootout";
        }

        return number is { } value ? $"{Ordinal(value)} period" : null;
    }

    private static string Ordinal(int value)
    {
        var suffix = (value % 100) is 11 or 12 or 13
            ? "th"
            : (value % 10) switch
            {
                1 => "st",
                2 => "nd",
                3 => "rd",
                _ => "th",
            };
        return string.Create(CultureInfo.InvariantCulture, $"{value}{suffix}");
    }

    private static string Score(int? away, int? home) =>
        away is null || home is null
            ? "–"
            : string.Create(CultureInfo.InvariantCulture, $"{away}–{home}");

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Join(params string?[] values)
    {
        var parts = values.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray();
        return parts.Length == 0 ? null : string.Join(" ", parts);
    }
}
