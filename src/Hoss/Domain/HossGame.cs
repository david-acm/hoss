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
  /// <summary>The first hand's dealer (an implementation choice); the deal then moves clockwise (rule 10).</summary>
  public static readonly Seat FirstDealer = new(1);

  /// <summary>Polecat stamps the stream version here.</summary>
  public long Version { get; set; }

  public GameStage Stage { get; init; } = GameStage.Lobby;

  /// <summary>The hand being (or last) played: 0 before the first deal, then 1, 2, ...</summary>
  public int HandNumber { get; init; }

  /// <summary>Who deals the current (or next) hand. Null in the lobby.</summary>
  public Seat? Dealer { get; init; }

  /// <summary>Whose move it is: the dealer while ReadyToDeal, the bidder, then the bid winner.</summary>
  public Seat? CurrentSeat { get; init; }

  /// <summary>
  /// Each seat's cards. Empty until the deal and between hands; never sent to a client as is — <c>GameView</c> redacts it.
  /// </summary>
  public IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Hands { get; init; } = new Dictionary<Seat, IReadOnlyList<Card>>();

  /// <summary>This hand's bids in bidding order.</summary>
  public IReadOnlyList<PlacedBid> Bids { get; init; } = [];

  /// <summary>The bid that won the bidding this hand, once all four have bid.</summary>
  public PlacedBid? WinningBid { get; init; }

  /// <summary>The seat playing alone this hand (Hoss or Double Hoss), or null.</summary>
  public Seat? LoneSeat { get; init; }

  /// <summary>The lone player's partner, who sits out this hand, or null.</summary>
  public Seat? SittingOut { get; init; }

  /// <summary>The seats that play this hand: everyone, or everyone but <see cref="SittingOut"/>.</summary>
  [JsonIgnore]
  public ActiveSeats ActiveSeats => LoneSeat is { } lone ? ActiveSeats.ForLonePlayer(lone) : ActiveSeats.Everyone;

  /// <summary>Game totals; they start at 0 and may go negative.</summary>
  public GameScore Scores { get; init; } = GameScore.Zero;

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

  public HossGame Apply(V1.PlayerReady e)
  {
    var game = this with { Players = [.. Players.Select(p => p.Id == e.PlayerId ? p with { Ready = true } : p)] };
    return game.EveryoneReady
      ? game with { Stage = GameStage.ReadyToDeal, Dealer = FirstDealer, CurrentSeat = FirstDealer }
      : game;
  }

  public HossGame Apply(V1.HandDealt e) => this with
  {
    Stage = GameStage.Bidding,
    HandNumber = e.HandNumber,
    Dealer = e.Dealer,
    CurrentSeat = e.Dealer.Next(),
    Hands = e.Hands,
    Bids = [],
    WinningBid = null,
    LoneSeat = null,
    SittingOut = null,
  };

  public HossGame Apply(V1.BidPlaced e)
  {
    // A Hoss hands the turn to the dealer: either the dealer may still overcall it (rule 5), or bidding
    // ended and BiddingWon moves the turn on to the winner anyway.
    var seat = Player(e.PlayerId)!.Seat;
    var next = e.Bid == Bid.Hoss ? Dealer!.Value : seat.Next();
    return this with { Bids = [.. Bids, new PlacedBid(e.PlayerId, seat, e.Bid)], CurrentSeat = next };
  }

  public HossGame Apply(V1.BiddingWon e)
  {
    var seat = Player(e.PlayerId)!.Seat;
    return this with { Stage = GameStage.SelectingTrump, CurrentSeat = seat, WinningBid = new PlacedBid(e.PlayerId, seat, e.Bid) };
  }

  public HossGame Apply(V1.PlayingAlone e) => this with { LoneSeat = Player(e.PlayerId)!.Seat, SittingOut = e.SittingOut };

  /// <summary>
  /// Clears the hand and passes the deal one seat clockwise (rule 10), ready for the next deal. The
  /// event that ends a hand (scoring) applies this.
  /// </summary>
  public HossGame NextHand()
  {
    var dealer = (Dealer ?? FirstDealer).Next();
    return this with { Stage = GameStage.ReadyToDeal, Dealer = dealer, CurrentSeat = dealer, Hands = new Dictionary<Seat, IReadOnlyList<Card>>(), Bids = [], WinningBid = null, LoneSeat = null, SittingOut = null };
  }

  /// <summary>Pure fold over the same Create/Apply methods. Error events are skipped (they have no Apply).</summary>
  public static HossGame Fold(HossGame? state, IEnumerable<object> events) =>
    events.Aggregate(state, (s, e) => (s, e) switch
    {
      (null, V1.GameCreated created) => Create(created),
      (null, _) => throw new InvalidOperationException($"A game stream must start with {nameof(V1.GameCreated)}, not {e.GetType().Name}."),
      (_, V1.PlayerJoined joined) => s.Apply(joined),
      (_, V1.PlayerReady ready) => s.Apply(ready),
      (_, V1.HandDealt dealt) => s.Apply(dealt),
      (_, V1.BidPlaced bid) => s.Apply(bid),
      (_, V1.BiddingWon won) => s.Apply(won),
      (_, V1.PlayingAlone alone) => s.Apply(alone),
      _ => s,
    })!;
}
