using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests;

/// <summary>Test builders: arrange state by folding the events that would have produced it.</summary>
public static class Lobby
{
  public static readonly GameId Code = new(4242);

  public static V1.GameCreated Created { get; } = new(Code);

  public static V1.PlayerJoined Joined(int id, string name, Team team, int seat) =>
    new(new PlayerId(id), name, team, new Seat(seat));

  /// <summary>A person seated since seat tokens: the stream keeps the hash of their token (null: carried over without one).</summary>
  public static V2.PlayerJoinedV2 JoinedV2(int id, string name, Team team, int seat, string? seatTokenHash) =>
    new(new PlayerId(id), name, team, new Seat(seat), seatTokenHash);

  public static V1.PlayerReady Ready(int id) => new(new PlayerId(id));

  public static HossGame Given(params object[] events) => HossGame.Fold(null, events);

  /// <summary>A full table: Ann (NS, 0), Bob (EW, 1), Cid (NS, 2), Dee (EW, 3).</summary>
  public static object[] FullTable { get; } =
  [
    Created,
    Joined(1, "Ann", Team.NorthSouth, 0),
    Joined(2, "Bob", Team.EastWest, 1),
    Joined(3, "Cid", Team.NorthSouth, 2),
    Joined(4, "Dee", Team.EastWest, 3),
  ];
}
