using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hoss.Load;

/// <summary>The run's parameters, as summary.json records them.</summary>
public sealed record RunParameters(
  string Target,
  string Scenario,
  string RunId,
  int Tables,
  string Duration,
  int RampPerMinute,
  double BotShare,
  double Think,
  IReadOnlyList<LoadStage> Plan,
  DateTimeOffset StartedAt,
  DateTimeOffset EndedAt,
  string? StoppedBecause);

/// <summary>Bot moves as one person at each bot table saw them (docs/load-testing.md#reading-summaryjson).</summary>
public sealed record BotMoves(double ExpectedMaxMs, SeriesSummary GapMs, SeriesSummary LatenessMs);

/// <summary>summary.json (docs/load-testing.md#reading-summaryjson).</summary>
public sealed record RunSummary(
  RunParameters Parameters,
  IReadOnlyDictionary<string, long> Tables,
  int Games,
  IReadOnlyDictionary<string, SeriesSummary> Routes,
  IReadOnlyDictionary<string, SeriesSummary> Steps,
  IReadOnlyDictionary<string, SeriesSummary> Hub,
  SeriesSummary PushToReread,
  BotMoves BotMoves)
{
  /// <summary>Everything <paramref name="measurements"/> holds, summarized.</summary>
  public static RunSummary From(RunParameters parameters, Measurements measurements, IReadOnlyDictionary<TableOutcome, long> tables, int games) => new(
    parameters,
    Enum.GetValues<TableOutcome>().ToDictionary(o => o.ToString(), o => tables.GetValueOrDefault(o), StringComparer.Ordinal),
    games,
    Summaries(measurements.WithPrefix(Measurements.Route)),
    Summaries(measurements.WithPrefix(Measurements.Step)),
    Summaries(measurements.WithPrefix(Measurements.Hub)),
    SeriesSummary.From(measurements.WithPrefix(Measurements.PushReread).GetValueOrDefault("") ?? []),
    new BotMoves(
      BotMoveTracker.ExpectedMax.TotalMilliseconds,
      SeriesSummary.From(measurements.WithPrefix(Measurements.BotGap).GetValueOrDefault("") ?? []),
      SeriesSummary.From(measurements.WithPrefix(Measurements.BotLateness).GetValueOrDefault("") ?? [])));

  private static Dictionary<string, SeriesSummary> Summaries(IReadOnlyDictionary<string, IReadOnlyCollection<Sample>> series) =>
    series.ToDictionary(s => s.Key, s => SeriesSummary.From(s.Value), StringComparer.Ordinal);

  public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
  {
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never,
  };

  public string ToJson() => JsonSerializer.Serialize(this, Json);
}
