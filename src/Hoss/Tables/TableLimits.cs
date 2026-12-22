using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace Hoss.Tables;

/// <summary>How a new table is started: against bots (LEARN TO PLAY included), or as a lobby for friends.</summary>
public enum TableKind
{
  Bots,
  Friends,
}

/// <summary>
/// How many tables may be in play before a new one is turned away (docs/table-limits.md): <see cref="Bots"/> for a new bot
/// table, <see cref="Friends"/> for a new table with friends, both compared with <b>all</b> the tables in play. 0 is no limit, the default. Read
/// from the configuration on every new table, so a change needs no restart.
/// </summary>
public sealed record TableLimits(int Bots, int Friends)
{
  public const string Section = "Hoss:TableLimits";
  public const string BotsKey = $"{Section}:Bots";
  public const string FriendsKey = $"{Section}:Friends";

  public static readonly TableLimits None = new(0, 0);

  /// <summary>What is wrong with the settings as written, or null. The limits above are already the safe reading of them.</summary>
  public string? Problem { get; init; }

  public int For(TableKind kind) => kind == TableKind.Bots ? Bots : Friends;

  public static TableLimits Read(IConfiguration configuration) => From(configuration[BotsKey], configuration[FriendsKey]);

  /// <summary>
  /// The limits as written. Never throws, so a typing mistake cannot stop the game: a value that is not a whole number of 0 or more
  /// is no limit. Bot tables always wait first: with a friends limit, a bot limit that is higher or missing counts as
  /// the friends limit.
  /// </summary>
  public static TableLimits From(string? bots, string? friends)
  {
    var problems = new List<string>();
    var limits = new TableLimits(Parse(BotsKey, bots, problems), Parse(FriendsKey, friends, problems));
    if (limits.Friends > 0 && limits.Bots > limits.Friends)
      problems.Add($"{BotsKey} is above {FriendsKey}, so bot tables stop at {FriendsKey} too");
    if (limits.Friends > 0 && (limits.Bots == 0 || limits.Bots > limits.Friends))
      limits = limits with { Bots = limits.Friends };
    return limits with { Problem = problems.Count == 0 ? null : string.Join("; ", problems) };
  }

  private static int Parse(string key, string? written, List<string> problems)
  {
    if (string.IsNullOrWhiteSpace(written))
      return 0;
    if (int.TryParse(written, NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit) && limit >= 0)
      return limit;
    problems.Add($"{key} is not a whole number of 0 or more, so it counts as no limit");
    return 0;
  }
}
