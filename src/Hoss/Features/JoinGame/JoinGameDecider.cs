using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.JoinGame;

public static class JoinGameDecider
{
  /// <summary>
  /// Seat the player at the lowest free seat of their chosen team (NS: 0 then 2, EW: 1 then 3), with the
  /// next id in join order. Two per team, so four at most. The endpoint draws the seat token; the stream
  /// keeps <paramref name="seatTokenHash"/>, its hash (docs/decisions/0005-seat-tokens.md).
  /// </summary>
  public static IReadOnlyList<object> Decide(JoinGame command, string seatTokenHash, HossGame state)
  {
    var name = command.Name?.Trim() ?? "";
    if (name.Length == 0)
      return [new PlayerNameRequired()];

    if (state.Players.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
      return [new PlayerNameTaken(name)];

    var seat = state.FreeSeats(command.Team).Cast<Seat?>().FirstOrDefault();
    if (seat is null)
      return [new TeamFull(command.Team)];

    return [new V2.PlayerJoinedV2(new PlayerId(state.Players.Count + 1), name, command.Team, seat.Value, seatTokenHash)];
  }
}
