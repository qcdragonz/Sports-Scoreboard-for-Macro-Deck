namespace HockeyLiveScores.Tests;

/// <summary>
/// Small, hand-written JSON documents that mirror the observed response shapes. These are synthetic:
/// they contain only the members the data layer reads and are not captured NHL response bodies.
/// </summary>
internal static class SyntheticNhlJson
{
    public const string FutureLanding = """
{
  "id": 2026020471,
  "gameState": "FUT",
  "gameScheduleState": "OK",
  "gameDate": "2026-12-05",
  "startTimeUTC": "2026-12-06T00:00:00Z",
  "gameType": 2,
  "season": 20262027,
  "periodDescriptor": null,
  "clock": null,
  "homeTeam": {
    "id": 12,
    "abbrev": "CAR",
    "placeName": { "default": "Carolina" },
    "commonName": { "default": "Hurricanes" }
  },
  "awayTeam": {
    "id": 10,
    "abbrev": "TOR",
    "placeName": { "default": "Toronto" },
    "commonName": { "default": "Maple Leafs" }
  }
}
""";

    public const string LiveLanding = """
{
  "id": 2026020467,
  "gameState": "LIVE",
  "gameScheduleState": "OK",
  "gameDate": "2026-12-05",
  "startTimeUTC": "2026-12-05T20:00:00Z",
  "periodDescriptor": { "number": 1, "periodType": "REG", "maxRegulationPeriods": 3 },
  "clock": { "timeRemaining": "03:33", "secondsRemaining": 213, "running": true, "inIntermission": false },
  "homeTeam": {
    "abbrev": "PIT",
    "placeName": { "default": "Pittsburgh" },
    "commonName": { "default": "Penguins" },
    "score": 0,
    "sog": 9
  },
  "awayTeam": {
    "abbrev": "NJD",
    "placeName": { "default": "New Jersey" },
    "commonName": { "default": "Devils" },
    "score": 3,
    "sog": 12
  }
}
""";

    public const string IntermissionLanding = """
{
  "id": 2026020466,
  "gameState": "LIVE",
  "gameScheduleState": "OK",
  "gameDate": "2026-12-05",
  "startTimeUTC": "2026-12-05T19:00:00Z",
  "periodDescriptor": { "number": 2, "periodType": "REG", "maxRegulationPeriods": 3 },
  "clock": { "timeRemaining": "10:45", "secondsRemaining": 645, "running": false, "inIntermission": true },
  "homeTeam": {
    "abbrev": "NSH",
    "placeName": { "default": "Nashville" },
    "commonName": { "default": "Predators" },
    "score": 1,
    "sog": 12
  },
  "awayTeam": {
    "abbrev": "CBJ",
    "placeName": { "default": "Columbus" },
    "commonName": { "default": "Blue Jackets" },
    "score": 1,
    "sog": 17
  }
}
""";

    public const string FinalRegulationLanding = """
{
  "id": 2026020448,
  "gameState": "FINAL",
  "gameScheduleState": "OK",
  "gameDate": "2026-12-04",
  "startTimeUTC": "2026-12-04T00:00:00Z",
  "periodDescriptor": { "number": 3, "periodType": "REG", "maxRegulationPeriods": 3 },
  "clock": { "timeRemaining": "00:00", "secondsRemaining": 0, "running": false, "inIntermission": false },
  "homeTeam": {
    "abbrev": "TOR",
    "placeName": { "default": "Toronto" },
    "commonName": { "default": "Maple Leafs" },
    "score": 1,
    "sog": 29
  },
  "awayTeam": {
    "abbrev": "FLA",
    "placeName": { "default": "Florida" },
    "commonName": { "default": "Panthers" },
    "score": 2,
    "sog": 24
  }
}
""";

    public const string OvertimeLanding = """
{
  "id": 2026010007,
  "gameState": "FINAL",
  "gameScheduleState": "OK",
  "gameDate": "2026-09-19",
  "startTimeUTC": "2026-09-19T23:00:00Z",
  "periodDescriptor": { "number": 4, "periodType": "OT", "maxRegulationPeriods": 3 },
  "clock": { "timeRemaining": "00:38", "secondsRemaining": 38, "running": false, "inIntermission": false },
  "homeTeam": {
    "abbrev": "MTL",
    "placeName": { "default": "Montreal" },
    "commonName": { "default": "Canadiens" },
    "score": 4,
    "sog": 30
  },
  "awayTeam": {
    "abbrev": "TOR",
    "placeName": { "default": "Toronto" },
    "commonName": { "default": "Maple Leafs" },
    "score": 3,
    "sog": 21
  }
}
""";

    public const string ShootoutLanding = """
{
  "id": 2026020065,
  "gameState": "OFF",
  "gameScheduleState": "OK",
  "gameDate": "2026-10-08",
  "startTimeUTC": "2026-10-09T02:00:00Z",
  "periodDescriptor": { "number": 5, "periodType": "SO", "maxRegulationPeriods": 3 },
  "clock": { "timeRemaining": "00:00", "secondsRemaining": 0, "running": false, "inIntermission": false },
  "homeTeam": {
    "abbrev": "VGK",
    "placeName": { "default": "Vegas" },
    "commonName": { "default": "Golden Knights" },
    "score": 4,
    "sog": 43
  },
  "awayTeam": {
    "abbrev": "TOR",
    "placeName": { "default": "Toronto" },
    "commonName": { "default": "Maple Leafs" },
    "score": 3,
    "sog": 24
  }
}
""";

    public const string MissingFieldsLanding = """
{
  "id": 2026020471,
  "gameState": "FUT"
}
""";

    public const string Schedule = """
{
  "currentSeason": 20262027,
  "clubTimezone": "America/Toronto",
  "games": [
    {
      "id": 2026020471,
      "gameDate": "2026-12-05",
      "startTimeUTC": "2026-12-06T00:00:00Z",
      "gameState": "FUT",
      "gameScheduleState": "OK",
      "homeTeam": { "abbrev": "CAR" },
      "awayTeam": { "abbrev": "TOR" }
    }
  ]
}
""";

    public const string DailyScores = """
{
  "currentDate": "2026-12-06",
  "games": [
    {
      "id": 2026020478,
      "gameDate": "2026-12-06",
      "startTimeUTC": "2026-12-07T00:00:00Z",
      "gameState": "LIVE",
      "gameScheduleState": "OK",
      "periodDescriptor": { "number": 2, "periodType": "REG", "maxRegulationPeriods": 3 },
      "clock": { "timeRemaining": "10:00", "secondsRemaining": 600, "running": true, "inIntermission": false },
      "homeTeam": { "abbrev": "MTL", "score": 1, "sog": 14 },
      "awayTeam": { "abbrev": "OTT", "score": 2, "sog": 11 }
    },
    {
      "id": 2026020479,
      "gameDate": "2026-12-06",
      "startTimeUTC": "2026-12-07T02:00:00Z",
      "gameState": "FUT",
      "gameScheduleState": "OK",
      "homeTeam": { "abbrev": "VGK" },
      "awayTeam": { "abbrev": "SEA" }
    },
    {
      "id": 2026020471,
      "gameDate": "2026-12-05",
      "startTimeUTC": "2026-12-06T00:30:00Z",
      "gameState": "OFF",
      "gameScheduleState": "OK",
      "periodDescriptor": { "number": 4, "periodType": "OT", "maxRegulationPeriods": 3 },
      "clock": { "timeRemaining": "01:17", "secondsRemaining": 77, "running": false, "inIntermission": false },
      "gameOutcome": { "lastPeriodType": "OT" },
      "homeTeam": { "abbrev": "CAR", "score": 4, "sog": 32 },
      "awayTeam": { "abbrev": "CBJ", "score": 1, "sog": 24 }
    }
  ]
}
""";

    public const string MalformedJson = "{";
}
