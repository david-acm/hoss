namespace Hoss.Domain;

/// <summary>
/// The names bots sit down with, unique within a game. The UI marks a bot as a bot, so the names carry no
/// "Bot" prefix. Four are always enough: at most three bots sit at a table (a human takes the last seat),
/// a human who joins later cannot take a bot's name, and a human seated first takes at most one of them.
/// </summary>
public static class BotNames
{
  public static IReadOnlyList<string> All { get; } = ["Ada", "Bix", "Cleo", "Dot"];

  /// <summary>
  /// A stand-in's name for the seat of a player who left: the first name nobody at the table shows and that is not
  /// the leaver's own, else the first nobody else at the table shows (at most three other seats, four names).
  /// </summary>
  public static string StandInFor(HossGame game, Seat seat)
  {
    var others = game.Players.Where(p => p.Seat != seat).Select(p => p.DisplayName).ToList();
    var leaver = game.Players.FirstOrDefault(p => p.Seat == seat)?.Name;
    var free = All.Where(name => !others.Contains(name, StringComparer.OrdinalIgnoreCase)).ToList();
    return free.FirstOrDefault(name => !string.Equals(name, leaver, StringComparison.OrdinalIgnoreCase)) ?? free[0];
  }

  /// <summary>The first name nobody at the table has (ignoring case).</summary>
  public static string NextFor(HossGame game) =>
    All.First(name => game.Players.All(p => !string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)));
}
