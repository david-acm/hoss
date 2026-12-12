using Hoss.Domain;

namespace Hoss.Features.GetGame;

/// <summary>
/// The redaction: the only way a <see cref="HossGame"/> leaves the server. The viewer sees their own cards
/// and, for every seat, only how many cards it holds. No viewer (a spectator, or the SignalR push) or a
/// viewer who is not seated sees no cards at all.
/// </summary>
public static class GameView
{
  public static GameResponse For(HossGame game, PlayerId? viewer) => new(
    game.GameId.Value,
    [.. game.Players.Select(p => new PlayerView(p.Id.Value, p.Name, p.Team, p.Seat.Number, p.Ready, HandOf(game, p.Seat).Count))],
    game.EveryoneReady,
    viewer is { } id && game.Player(id) is { } player ? HandOf(game, player.Seat) : []);

  private static IReadOnlyList<Card> HandOf(HossGame game, Seat seat) =>
    game.Hands.TryGetValue(seat, out var cards) ? cards : [];
}
