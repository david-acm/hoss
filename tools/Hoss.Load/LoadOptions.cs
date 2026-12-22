using System.Globalization;
using System.Text.RegularExpressions;

namespace Hoss.Load;

/// <summary>The scenarios built so far (docs/load-testing.md#scenarios); S3, S4, S5 and S7 are still to come.</summary>
public enum LoadScenario
{
  /// <summary>Steady: <see cref="LoadOptions.Tables"/> tables for <see cref="LoadOptions.Duration"/>.</summary>
  S1,

  /// <summary>Ramp to break: tables added every minute until errors or latency blow up, then stop.</summary>
  S2,

  /// <summary>Bot-heavy: bot tables added every minute until the bot queue saturates (bot moves come late).</summary>
  S6,
}

/// <summary>One run's parameters, as given on the command line (or each scenario's default).</summary>
public sealed record LoadOptions(
  Uri Target,
  LoadScenario Scenario,
  string RunId,
  int Tables,
  TimeSpan Duration,
  int RampPerMinute,
  double BotShare,
  double Think,
  string Out)
{
  public const string Usage = """
    Usage: dotnet run --project tools/Hoss.Load -c Release -- --target <https base url> --scenario <S1|S2|S6>
             --run-id <id> --out <dir> [--tables N] [--duration <TimeSpan>] [--ramp-per-minute N] [--bot-share 0..1]
             [--think <factor>]
      --target           the app to load: a staging copy of prod, or http://localhost:5080. Never prod (refused, exit 2).
      --scenario         S1 steady, S2 ramp to break, S6 bot-heavy.
      --run-id           letters, digits and '-', at most 16: players are named load-<run-id>-<n>.
      --out              where the reports, summary.json and games.txt go.
      --tables           tables at the start (S1: all of them). Defaults: S1 5, S2 2, S6 5.
      --duration         how long (S2, S6: at most), e.g. 00:05:00, 90s, 5m, 1h. Defaults: S1 5m, S2 30m, S6 20m.
      --ramp-per-minute  tables added each minute (S2, S6). Defaults: S2 5, S6 10; S1 ignores it.
      --bot-share        share of tables that are 1 person + 3 bots, the rest 4 people. Defaults: S1, S2 0.5; S6 1.
      --think            scales the 1-3 s think time of each virtual person (0 for no thinking). Default 1.
    """;

  /// <summary>The longest run id: <c>load-</c> + id + <c>-</c> + a player number must fit a name (30 characters).</summary>
  public const int MaxRunIdLength = 16;

  private static readonly Regex RunIdShape = new("^[A-Za-z0-9-]+$", RegexOptions.CultureInvariant);

  /// <summary>The options, or the reason they are not usable (an unknown option, a missing or bad value).</summary>
  public static (LoadOptions? Options, string? Error) Parse(IReadOnlyList<string> args)
  => throw new NotImplementedException();

  /// <summary>Each scenario's defaults (docs/load-testing.md#scenarios).</summary>
  public static (int Tables, TimeSpan Duration, int Ramp, double BotShare) DefaultsFor(LoadScenario scenario) => throw new NotImplementedException();

  private static readonly HashSet<string> Known =
    ["--target", "--scenario", "--run-id", "--tables", "--duration", "--ramp-per-minute", "--bot-share", "--think", "--out"];

  private static bool TryCount(string text, int min, out int value) =>
    int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= min;

  private static bool TryNumber(string text, out double value) =>
    double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);

  /// <summary>A TimeSpan (<c>00:05:00</c>) or a number with a unit: <c>90s</c>, <c>5m</c>, <c>1h</c>.</summary>
  internal static bool TryDuration(string text, out TimeSpan value)
  => throw new NotImplementedException();
}
