using Hoss.Domain;

namespace Hoss.Ui;

/// <summary>
/// Opens a new table with this player seated, and remembers the seat as this device's way back and how it came in. Each
/// way in answers the address of the table to go to, or null when none was opened: <see cref="GameSession.Error"/> and
/// <see cref="GameSession.Full"/> then say why, and nothing is remembered.
/// </summary>
public sealed class NewTable(GameSession session, SeatMemory seats, PlayerMemory player, GameSettings settings, JustStarted started)
{
  /// <summary>A table with this player on North-South: its lobby, where the code and the invite are.</summary>
  public async Task<string?> WithFriendsAsync()
  {
    if (await session.PlayWithFriendsAsync() is not { } gameId)
      return null;
    await RememberAsync(gameId, WayIn.Friends);
    return $"/games/{gameId}?playerId={session.PlayerId}";
  }

  /// <summary>A table of three <paramref name="level"/> bots (partner and both opponents), straight to the cards.</summary>
  public async Task<string?> WithBotsAsync(BotLevel level) => await DealtAsync(await session.PlayWithBotsAsync(level));

  /// <summary>
  /// An Easy bot table (one call, the server seats the lesson) opened as a one-hand lesson, the coach's bubbles on
  /// (<c>learn=true</c>) and Guided on, so the cards you can't play are faded. It is a real game: after the lesson it plays
  /// on as one.
  /// </summary>
  public async Task<string?> ForALessonAsync()
  {
    if (await DealtAsync(await session.LearnToPlayAsync()) is not { } table)
      return null;
    settings.SetGuided(true);
    return $"{table}&learn=true";
  }

  /// <summary>A table that is dealt at once: it shows who plays with whom first. A lesson is a bot table too.</summary>
  private async Task<string?> DealtAsync(int? opened)
  {
    if (opened is not { } gameId)
      return null;
    await RememberAsync(gameId, WayIn.Bots);
    started.Mark(gameId);
    return $"/games/{gameId}/play?playerId={session.PlayerId}";
  }

  private async Task RememberAsync(int gameId, WayIn way)
  {
    await seats.RememberAsync(gameId, session.PlayerId!.Value, session.Name, session.Token);
    await player.RememberAsync(session.Name, way);
  }
}
