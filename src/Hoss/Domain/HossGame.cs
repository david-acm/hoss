using System.Text.Json.Serialization;
using static Hoss.Domain.HossEvents;

namespace Hoss.Domain;

/// <summary>A player at the table. Their team follows from the seat.</summary>
public sealed record SeatedPlayer(PlayerId Id, string Name, Seat Seat, bool Ready)
{
  [JsonIgnore]
  public Team Team => Seat.Team;
}

/// <summary>
/// The game: both the aggregate the deciders read and the read model GetGame returns. Polecat keeps it
/// as an Inline self-aggregating snapshot through the conventional <c>Create</c>/<c>Apply</c> methods;
/// <see cref="Fold"/> runs the same methods in memory for deciders, tests and endpoint responses.
/// </summary>
public sealed record HossGame(string Id, GameId GameId, IReadOnlyList<SeatedPlayer> Players)
{
  /// <summary>Polecat stamps the stream version here.</summary>
  public long Version { get; set; }

  /// <summary>Four seated: two per team.</summary>
  public bool IsFull => throw new NotImplementedException();

  /// <summary>Four seated and every one of them ready.</summary>
  public bool EveryoneReady => throw new NotImplementedException();

  public SeatedPlayer? Player(PlayerId id) => throw new NotImplementedException();

  /// <summary>The team's empty seats, lowest first.</summary>
  public IEnumerable<Seat> FreeSeats(Team team) => throw new NotImplementedException();

  public static HossGame Create(V1.GameCreated e) => throw new NotImplementedException();

  public HossGame Apply(V1.PlayerJoined e) => throw new NotImplementedException();

  public HossGame Apply(V1.PlayerReady e) => throw new NotImplementedException();

  /// <summary>Pure fold over the same Create/Apply methods. Error events are skipped (they have no Apply).</summary>
  public static HossGame Fold(HossGame? state, IEnumerable<object> events) => throw new NotImplementedException();
}
