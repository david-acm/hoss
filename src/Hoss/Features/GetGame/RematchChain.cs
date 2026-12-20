using Hoss.Domain;
using Polecat;

namespace Hoss.Features.GetGame;

/// <summary>
/// The games before this one in its chain of rematches, read from what is stored: a rematch is linked only from the
/// finished game (<see cref="HossEvents.V1.RematchStarted"/>, its snapshot's <see cref="HossGame.RematchGameId"/>), so
/// each step back looks for the snapshot that points at the game in hand. No new event, no new table.
/// </summary>
public static class RematchChain
{
  /// <summary>A night is a handful of games; this only bounds the walk.</summary>
  public const int MaxGames = 100;

  // The snapshot that points at a game. Raw SQL: Polecat's LINQ can't compare a value type to its stored bare number.
  // The snapshot table is Polecat's for HossGame in the hoss schema (CritterStack); GetGameShould pins it.
  private const string Predecessor =
    "select top 1 id, data from hoss.pc_doc_hossgame where JSON_VALUE(data, '$.rematchGameId') = ?";

  /// <summary>Whether the screens showing the series are up: the lobby and the game-won screen. Nothing is read otherwise.</summary>
  public static bool Shown(HossGame game) => game.Stage is GameStage.Lobby or GameStage.Finished;

  /// <summary>The finished games before <paramref name="game"/>, oldest first; empty for a game that is not a rematch.</summary>
  public static async Task<IReadOnlyList<HossGame>> EarlierAsync(IQuerySession session, HossGame game, CancellationToken ct)
  {
    var earlier = new List<HossGame>();
    var next = game.GameId;
    while (earlier.Count < MaxGames - 1
      && (await session.AdvancedSql.QueryAsync<HossGame>(Predecessor, ct, next.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)))
        .FirstOrDefault() is { } before)
    {
      earlier.Insert(0, before);
      next = before.GameId;
    }

    return earlier;
  }
}
