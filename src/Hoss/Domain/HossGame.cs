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

  /// <summary>
  /// Each seat's cards. Empty until the deal; never sent to a client as is — <c>GameView</c> redacts it.
  /// </summary>
  public IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Hands { get; init; } = new Dictionary<Seat, IReadOnlyList<Card>>();

  /// <summary>Four seated: two per team.</summary>
  [JsonIgnore]
  public bool IsFull => Players.Count == Seat.Count;

  /// <summary>Four seated and every one of them ready.</summary>
  [JsonIgnore]
  public bool EveryoneReady => IsFull && Players.All(p => p.Ready);

  public SeatedPlayer? Player(PlayerId id) => Players.FirstOrDefault(p => p.Id == id);

  /// <summary>The team's empty seats, lowest first.</summary>
  public IEnumerable<Seat> FreeSeats(Team team) =>
    Seat.Of(team).Where(seat => Players.All(p => p.Seat != seat));

  public static HossGame Create(V1.GameCreated e) => new(e.GameId.StreamKey, e.GameId, []);

  public HossGame Apply(V1.PlayerJoined e) =>
    this with { Players = [.. Players, new SeatedPlayer(e.PlayerId, e.Name, e.Seat, Ready: false)] };

  public HossGame Apply(V1.PlayerReady e) =>
    this with { Players = [.. Players.Select(p => p.Id == e.PlayerId ? p with { Ready = true } : p)] };

  /// <summary>Pure fold over the same Create/Apply methods. Error events are skipped (they have no Apply).</summary>
  public static HossGame Fold(HossGame? state, IEnumerable<object> events) =>
    events.Aggregate(state, (s, e) => (s, e) switch
    {
      (null, V1.GameCreated created) => Create(created),
      (null, _) => throw new InvalidOperationException($"A game stream must start with {nameof(V1.GameCreated)}, not {e.GetType().Name}."),
      (_, V1.PlayerJoined joined) => s.Apply(joined),
      (_, V1.PlayerReady ready) => s.Apply(ready),
      _ => s,
    })!;
}
