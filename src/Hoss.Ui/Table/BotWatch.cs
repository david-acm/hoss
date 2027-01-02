using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>A look the page takes at a table that waits for the server: after <paramref name="For"/>, if it still shows <paramref name="Version"/>.</summary>
public sealed record BotCheck(int GameId, long Version, TimeSpan For);

/// <summary>
/// When to look again at a table that waits for a bot. A bot takes a second or two, so a longer wait mostly means that it has
/// moved and this page never heard: in a deploy the new server plays it while the page is still connected to the old one
/// (docs/decisions/0006-one-app-copy.md), or the network dropped the connection without a word. It looks later and later while
/// the bot really is slow. It never looks while a person is to bid, name trump, swap or play: that wait has no end of its own, and an open tab
/// would read for good. People who answer a Hoss have a time limit on the server, so that wait it does watch.
/// It keeps no clock: the page starts the wait an answer asks for.
/// </summary>
public sealed class BotWatch
{
  /// <summary>Longer than any bot takes over a bid, trump or a card: the slowest, the first bid of a game, is out within 5.1 s (BotSettings).</summary>
  public static readonly TimeSpan Slow = TimeSpan.FromSeconds(7);

  /// <summary>Longer than a bot waits before it deals the next hand: up to 15 s, for the hand summary (BotSettings.DealDelay).</summary>
  public static readonly TimeSpan SlowDeal = TimeSpan.FromSeconds(18);

  /// <summary>The longest wait between two looks.</summary>
  public static readonly TimeSpan Longest = TimeSpan.FromSeconds(30);

  private BotCheck? _due;

  /// <summary>The page shows <paramref name="view"/> now (null: no table, or the page is leaving).</summary>
  /// <returns>The look to start waiting for, or null: nothing to wait for, or that wait is running already.</returns>
  public BotCheck? Follow(TableView? view)
  {
    if (view is null || !ServerMoves(view))
    {
      _due = null;
      return null;
    }

    if (_due is { } due && due.GameId == view.Game.GameId && due.Version == view.Game.Version)
      return null;
    return _due = new(view.Game.GameId, view.Game.Version,
      view.Stage == GameStage.ReadyToDeal && view.Game.HandNumber > 0 ? SlowDeal : Slow);
  }

  /// <summary>The table hasn't changed since <paramref name="check"/>'s wait began.</summary>
  public bool StillDue(BotCheck check) => check == _due;

  /// <summary>
  /// The next look when this one found nothing new, after twice the wait, or after the same wait when it never
  /// <paramref name="reached"/> the server and so learned nothing. Null when the table has moved on meanwhile.
  /// </summary>
  public BotCheck? Again(BotCheck check, bool reached = true)
  {
    if (!StillDue(check))
      return null;
    if (!reached)
      return check;
    var twice = check.For * 2;
    return _due = check with { For = twice < Longest ? twice : Longest };
  }

  /// <summary>A bot is to move, or the server soon passes for the people who have not answered a Hoss (<c>GameResponse.AnswerSeconds</c>).</summary>
  private static bool ServerMoves(TableView view) =>
    view.Stage is not (GameStage.Lobby or GameStage.Finished)
    && (view.Game.AnswerSeconds is not null || view.ToMove.Any(seat => view.At(seat) is { Bot: not null }));
}
