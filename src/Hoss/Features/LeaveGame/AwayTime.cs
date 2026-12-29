using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Hoss.Features.LeaveGame;

/// <summary>
/// The one setting for how long a player may have no page on screen before they count as having left (docs/away.md): whole seconds,
/// read from the configuration each time a page goes away, so a change needs no restart. 0 switches it off.
/// </summary>
public sealed partial class AwayTime(IConfiguration configuration, ILogger<AwayTime> log)
{
  public const string Key = "Hoss:AwaySeconds";

  /// <summary>Unset: long enough to read a message or reload the page, short enough that a table does not wait long.</summary>
  public const int Default = 10;

  public const int Longest = 300;

  /// <summary>The time in force now, or null when it is off. A value that can't be used is logged, a Warning each time it is read.</summary>
  public TimeSpan? Limit
  {
    get
    {
      var (seconds, problem) = From(configuration[Key]);
      if (problem is not null)
        Unclear(log, seconds, problem);
      return seconds == 0 ? null : TimeSpan.FromSeconds(seconds);
    }
  }

  /// <summary>The setting as written. Never throws: anything it can't be is the default, with what is wrong.</summary>
  public static (int Seconds, string? Problem) From(string? written)
  {
    if (string.IsNullOrWhiteSpace(written))
      return (Default, null);
    if (int.TryParse(written, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 0 and <= Longest)
      return (seconds, null);
    return (Default, $"{Key} is not a whole number from 0 to {Longest}, so it counts as {Default}");
  }

  [LoggerMessage(Level = LogLevel.Warning, Message = "Time a player may be away: {AwaySeconds} seconds; {Problem}")]
  private static partial void Unclear(ILogger logger, int awaySeconds, string problem);
}
