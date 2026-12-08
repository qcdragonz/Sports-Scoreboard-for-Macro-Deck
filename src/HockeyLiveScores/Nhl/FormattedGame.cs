namespace HockeyLiveScores.Nhl;

/// <summary>
/// Display-ready values. Every optional field is null when the response did not contain the value; the
/// formatter never substitutes zero, an empty string or a guessed clock.
/// </summary>
public sealed record FormattedGame
{
    public string? Matchup { get; init; }

    public string? Scoreline { get; init; }

    public int? HomeScore { get; init; }

    public int? AwayScore { get; init; }

    public int? HomeShotsOnGoal { get; init; }

    public int? AwayShotsOnGoal { get; init; }

    public string? ShotsLine { get; init; }

    public string? Period { get; init; }

    public string? Clock { get; init; }

    public bool IsIntermission { get; init; }

    public string? ScheduledStartLocal { get; init; }

    public string? Status { get; init; }

    public string? Detail { get; init; }
}
