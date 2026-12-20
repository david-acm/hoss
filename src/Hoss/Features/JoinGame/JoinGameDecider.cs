using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.JoinGame;

public static class JoinGameDecider
{
  /// <summary>
  /// Seat the player at the lowest free seat of their chosen team (NS: 0 then 2, EW: 1 then 3), with the
  /// next id in join order. Two per team, so four at most. The endpoint draws the seat token; the stream
  /// keeps <paramref name="seatTokenHash"/>, its hash (docs/decisions/0005-seat-tokens.md). The one place a typed name is
  /// stored, so the one place <see cref="PlayerName"/>'s rules are applied (PlayWithBots seats its person through here).
  /// </summary>
  public static IReadOnlyList<object> Decide(JoinGame command, string seatTokenHash, HossGame state)
  {
    // The name rules (PlayerName): cleaned of invisible characters and extra spaces, then checked for length and the
    // blocklist. The name is stored as cleaned. Names already stored are never checked again.
    var name = PlayerName.Normalize(command.Name);
    if (PlayerName.Check(name) is { } broken)
      return [broken];

    if (state.Players.Any(p => string.Equals(PlayerName.Normalize(p.Name), name, StringComparison.OrdinalIgnoreCase)))
      return [new PlayerNameTaken(name)];

    var seat = state.FreeSeats(command.Team).Cast<Seat?>().FirstOrDefault();
    if (seat is null)
      return [new TeamFull(command.Team)];

    return [new V2.PlayerJoinedV2(new PlayerId(state.Players.Count + 1), name, command.Team, seat.Value, seatTokenHash)];
  }
}
