namespace Hoss.Domain;

/// <summary>Who may act for a seat once players can leave a game (docs/decisions/0004-leaving-a-game.md).</summary>
public static class Seating
{
  /// <summary>Dealt or being dealt: past the lobby, not yet won. Leaving, stand-ins and coming back happen only here.</summary>
  public static bool InPlay(HossGame game) => game.Stage is not (GameStage.Lobby or GameStage.Finished);

  /// <summary>
  /// The error for a move by a seat that waits for its player (who left, with no stand-in bot), or null. A move
  /// a stand-in bot makes uses the seat's id too, and is allowed.
  /// </summary>
  public static IHossError? Refuse(SeatedPlayer player) => player.Waiting ? new PlayerLeftTheGame(player.Id) : null;
}
