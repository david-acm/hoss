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
  /// <summary>
  /// Whether the virtual players apply a push's view when safe instead of re-reading (#405): not an option, but the
  /// target's own <c>PushPayload</c> flag, read once at the start, so a run loads the target as its players' pages would.
  /// </summary>
  public bool ApplyPushes { get; init; }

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
  {
    var given = new Dictionary<string, string>(StringComparer.Ordinal);
    for (var i = 0; i < args.Count; i++)
    {
      var name = args[i];
      if (!Known.Contains(name))
        return (null, $"Unknown option '{name}'.");
      if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
        return (null, $"{name} needs a value.");
      given[name] = args[++i];
    }

    foreach (var required in new[] { "--target", "--scenario", "--run-id", "--out" })
      if (!given.ContainsKey(required))
        return (null, $"{required} is required.");

    if (!Uri.TryCreate(given["--target"], UriKind.Absolute, out var target))
      return (null, $"--target '{given["--target"]}' is not an absolute address.");
    if (!Enum.TryParse<LoadScenario>(given["--scenario"], ignoreCase: true, out var scenario) || !Enum.IsDefined(scenario))
      return (null, $"--scenario '{given["--scenario"]}' is not one of S1, S2, S6.");
    var runId = given["--run-id"];
    if (runId.Length > MaxRunIdLength || !RunIdShape.IsMatch(runId))
      return (null, $"--run-id '{runId}' must be letters, digits and '-', at most {MaxRunIdLength}.");

    var defaults = DefaultsFor(scenario);
    var tables = defaults.Tables;
    var duration = defaults.Duration;
    var ramp = defaults.Ramp;
    var botShare = defaults.BotShare;
    var think = 1.0;

    if (given.TryGetValue("--tables", out var text) && !TryCount(text, min: 1, out tables))
      return (null, $"--tables '{text}' must be a whole number of at least 1.");
    if (given.TryGetValue("--duration", out text) && !(TryDuration(text, out duration) && duration > TimeSpan.Zero))
      return (null, $"--duration '{text}' must be a positive time, e.g. 00:05:00 or 5m.");
    if (given.TryGetValue("--ramp-per-minute", out text) && !TryCount(text, min: 0, out ramp))
      return (null, $"--ramp-per-minute '{text}' must be a whole number of at least 0.");
    if (given.TryGetValue("--bot-share", out text) && !(TryNumber(text, out botShare) && botShare is >= 0 and <= 1))
      return (null, $"--bot-share '{text}' must be a number from 0 to 1.");
    if (given.TryGetValue("--think", out text) && !(TryNumber(text, out think) && think is >= 0 and <= 100))
      return (null, $"--think '{text}' must be a number from 0 to 100.");

    return (new LoadOptions(target, scenario, runId, tables, duration, ramp, botShare, think, given["--out"]), null);
  }

  /// <summary>Each scenario's defaults (docs/load-testing.md#scenarios).</summary>
  public static (int Tables, TimeSpan Duration, int Ramp, double BotShare) DefaultsFor(LoadScenario scenario) => scenario switch
  {
    LoadScenario.S1 => (5, TimeSpan.FromMinutes(5), 0, 0.5),
    LoadScenario.S2 => (2, TimeSpan.FromMinutes(30), 5, 0.5),
    LoadScenario.S6 => (5, TimeSpan.FromMinutes(20), 10, 1.0),
    _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
  };

  private static readonly HashSet<string> Known =
    ["--target", "--scenario", "--run-id", "--tables", "--duration", "--ramp-per-minute", "--bot-share", "--think", "--out"];

  private static bool TryCount(string text, int min, out int value) =>
    int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= min;

  private static bool TryNumber(string text, out double value) =>
    double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);

  /// <summary>A TimeSpan (<c>00:05:00</c>) or a number with a unit: <c>90s</c>, <c>5m</c>, <c>1h</c>.</summary>
  internal static bool TryDuration(string text, out TimeSpan value)
  {
    if (text.Length > 1 && char.IsDigit(text[0]) && text[^1] is 's' or 'm' or 'h'
        && int.TryParse(text[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
    {
      value = text[^1] switch
      {
        's' => TimeSpan.FromSeconds(amount),
        'm' => TimeSpan.FromMinutes(amount),
        _ => TimeSpan.FromHours(amount),
      };
      return true;
    }

    return TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out value);
  }
}
