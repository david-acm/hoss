using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using static Hoss.Domain.HossEvents;

namespace Hoss.Domain;

/// <summary>A player at the table. Their team follows from the seat.</summary>
public sealed record SeatedPlayer(PlayerId Id, string Name, Seat Seat, bool Ready)
{
  /// <summary>The bot's level, or null for a human. Also set while a stand-in bot plays the seat of a player who left.</summary>
  public BotLevel? Bot { get; init; }

  /// <summary>
  /// The person who holds this seat left the game (docs/decisions/0004-leaving-a-game.md). With no
  /// <see cref="Bot"/> the seat waits, and play stops at its move; with one, the stand-in bot plays it.
  /// </summary>
  public bool Left { get; init; }

  /// <summary>
  /// The stand-in bot's name while one plays the seat of a player who left; also a bot's own name once its level was
  /// changed in the lobby. Null otherwise.
  /// </summary>
  public string? StandIn { get; init; }

  /// <summary>
  /// The SHA-256 of the seat's token (<see cref="SeatToken"/>); null for a bot's seat and for a seat taken before
  /// seat tokens. Never leaves the server: <c>GameView</c> does not show it.
  /// </summary>
  public string? SeatTokenHash { get; init; }

  /// <summary>
  /// Whether <paramref name="token"/> proves the caller holds this seat. A seat with a token needs that token. A seat
  /// taken before tokens existed has none and stays open, so games in progress at the deploy keep working; a bot's own
  /// seat has none either, but nobody acts for a bot over HTTP.
  /// </summary>
  public bool Proves(string? token) =>
    SeatTokenHash is not { } hash
      ? Bot is null || Left
      : !string.IsNullOrEmpty(token)
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(hash), Encoding.ASCII.GetBytes(SeatToken.Hash(token)));

  /// <summary>The player left and no bot took the seat: it waits, and nobody moves for it.</summary>
  [JsonIgnore]
  public bool Waiting => Left && Bot is null;

  /// <summary>A person sitting at the table: neither a bot nor someone who left.</summary>
  [JsonIgnore]
  public bool IsPerson => Bot is null && !Left;

  /// <summary>Who the table sees in the seat: the stand-in bot's name while one plays it, else the player's.</summary>
  [JsonIgnore]
  public string DisplayName => StandIn ?? Name;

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
  /// Every seat that may move now: <see cref="CurrentSeat"/> alone, except that after a Hoss the other three players
  /// are asked at the same time (<see cref="BidOrder"/>), and <see cref="CurrentSeat"/> is the first of them.
  /// </summary>
  [JsonIgnore]
  public IReadOnlyList<Seat> ToMove =>
    Stage == GameStage.Bidding && Dealer is { } dealer ? BidOrder.Asked(dealer, Bids)
    : CurrentSeat is { } seat ? [seat]
    : [];

  /// <summary>A Hoss waits for an answer: the others have <see cref="AnswerSeconds"/> for it.</summary>
  [JsonIgnore]
  public bool AnsweringAHoss => Stage == GameStage.Bidding && Bids.Any(b => b.Bid == Bid.Hoss) && ToMove.Count > 0;

  /// <summary>The time to answer kept with this hand's Hoss (<see cref="V1.BidPlaced.AnswerSeconds"/>); null without one.</summary>
  public int? HossAnswerSeconds { get; init; }

  /// <summary>How many seconds the Hoss that waits for an answer gives, from the moment it was called; null when none waits, or with no limit.</summary>
  [JsonIgnore]
  public int? AnswerSeconds => AnsweringAHoss && (HossAnswerSeconds ?? BidRules.HossAnswerSeconds) is > 0 and var seconds ? seconds : null;

  /// <summary>
  /// Each seat's cards. Empty until the deal and between hands; never sent to a client as is — <c>GameView</c> redacts it.
  /// </summary>
  public IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Hands { get; init; } = new Dictionary<Seat, IReadOnlyList<Card>>();

  /// <summary>
  /// This hand's cards as they were dealt, kept until the hand is scored (then it becomes <see cref="LastDeal"/>).
  /// Never sent to a client: <c>GameView</c> does not show it.
  /// </summary>
  public IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Dealt { get; init; } = new Dictionary<Seat, IReadOnlyList<Card>>();

  /// <summary>The last scored hand as it was dealt, with its Hoss swap; kept from its scoring until the next deal.</summary>
  public DealtHand? LastDeal { get; init; }

  /// <summary>This hand's bids in bidding order. A seat can be in it twice: its own bid, then its answer to a Hoss.</summary>
  public IReadOnlyList<PlacedBid> Bids { get; init; } = [];

  /// <summary>The bid that won the bidding this hand, once it is over.</summary>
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

  /// <summary>The trump the bid winner named this hand; null until then.</summary>
  public Suit? Trump { get; init; }

  /// <summary>Who leads the trick in progress; null outside play.</summary>
  public Seat? TrickLeader { get; init; }

  /// <summary>The cards played to the trick in progress, in play order.</summary>
  public IReadOnlyList<Play> TrickPlays { get; init; } = [];

  /// <summary>This hand's completed tricks, in order. Tricks won per seat and team are counted from here.</summary>
  public IReadOnlyList<TakenTrick> TricksTaken { get; init; } = [];

  /// <summary>The lone player's answer to the exchange this hand (rules 7, 8); null until asked.</summary>
  public PartnerAsk? PartnerAsk { get; init; }

  /// <summary>The card the partner gave the lone player this hand; null until given.</summary>
  public Card? ReceivedCard { get; init; }

  /// <summary>Whether the lone player got rid of a card this hand. Which card is never kept here or shown.</summary>
  public bool Discarded { get; init; }

  /// <summary>The last completed trick. Kept after the hand ends, until the next deal.</summary>
  public TakenTrick? LastTrick { get; init; }

  /// <summary>How the last hand went. Set when a hand is scored, kept until the next deal.</summary>
  public HandResult? LastHand { get; init; }

  /// <summary>Every scored hand of the game, in order. Kept for the whole game (the game-won screen shows it).</summary>
  public IReadOnlyList<ScoredHand> History { get; init; } = [];

  /// <summary>The team that reached 31 or more; null while the game goes on.</summary>
  public Team? Winner { get; init; }

  /// <summary>The next game, once a player started the rematch of this finished one; null until then.</summary>
  public GameId? RematchGameId { get; init; }

  /// <summary>The trick in progress, rebuilt with the engine's <see cref="Trick"/>; null outside play.</summary>
  [JsonIgnore]
  public Trick? CurrentTrick => Trump is { } trump && TrickLeader is { } leader
    ? TrickPlays.Aggregate(Trick.Start(leader, trump, ActiveSeats), (trick, play) => trick.With(play.Seat, play.Card))
    : null;

  public int TricksWonBy(Team team) => TricksTaken.Count(t => t.Winner.Team == team);

  public int TricksWonBy(Seat seat) => TricksTaken.Count(t => t.Winner == seat);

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

  public HossGame Apply(V2.PlayerJoinedV2 e) =>
    this with { Players = [.. Players, new SeatedPlayer(e.PlayerId, e.Name, e.Seat, Ready: false) { SeatTokenHash = e.SeatTokenHash }] };

  /// <summary>A bot is ready as it sits down, so a bot taking the last seat next to three ready players starts the game.</summary>
  public HossGame Apply(V1.BotSeated e) =>
    (this with { Players = [.. Players, new SeatedPlayer(e.PlayerId, e.Name, e.Seat, Ready: true) { Bot = e.Level }] }).StartWhenEveryoneReady();

  public HossGame Apply(V1.PlayerReady e) =>
    (this with { Players = [.. Players.Select(p => p.Id == e.PlayerId ? p with { Ready = true } : p)] }).StartWhenEveryoneReady();

  private HossGame StartWhenEveryoneReady() => EveryoneReady
    ? this with { Stage = GameStage.ReadyToDeal, Dealer = FirstDealer, CurrentSeat = FirstDealer }
    : this;

  public HossGame Apply(V1.HandDealt e) => this with
  {
    Stage = GameStage.Bidding,
    HandNumber = e.HandNumber,
    Dealer = e.Dealer,
    CurrentSeat = e.Dealer.Next(),
    Hands = e.Hands,
    Dealt = e.Hands,
    LastDeal = null,
    Bids = [],
    HossAnswerSeconds = null,
    WinningBid = null,
    LoneSeat = null,
    SittingOut = null,
    PartnerAsk = null,
    ReceivedCard = null,
    Discarded = false,
    LastTrick = null,
    LastHand = null,
  };

  public HossGame Apply(V1.BidPlaced e)
  {
    // Nobody left to ask (null): bidding is over, and BiddingWon, in the same append, gives the winner the turn.
    IReadOnlyList<PlacedBid> bids = [.. Bids, new PlacedBid(e.PlayerId, Player(e.PlayerId)!.Seat, e.Bid)];
    return this with
    {
      Bids = bids,
      CurrentSeat = BidOrder.Asked(Dealer!.Value, bids) is [var next, ..] ? next : null,
      HossAnswerSeconds = e.AnswerSeconds ?? HossAnswerSeconds,
    };
  }

  public HossGame Apply(V1.BiddingWon e)
  {
    var seat = Player(e.PlayerId)!.Seat;
    return this with { Stage = GameStage.SelectingTrump, CurrentSeat = seat, WinningBid = new PlacedBid(e.PlayerId, seat, e.Bid) };
  }

  public HossGame Apply(V1.PlayingAlone e) => this with { LoneSeat = Player(e.PlayerId)!.Seat, SittingOut = e.SittingOut };

  /// <summary>A lone player answers the exchange next (rules 5, 7); otherwise play opens.</summary>
  public HossGame Apply(V1.TrumpSelected e) => LoneSeat is { } lone
    ? this with { Stage = GameStage.Exchanging, Trump = e.Trump, CurrentSeat = lone }
    : (this with { Trump = e.Trump }).OpenPlay();

  /// <summary>A skip opens play; any other request hands the turn to the partner who sits out.</summary>
  public HossGame Apply(V1.PartnerCardAsked e)
  {
    var game = this with { PartnerAsk = new PartnerAsk(e.Request, e.Suit) };
    return e.Request == PartnerCardRequest.Skip ? game.OpenPlay() : game with { CurrentSeat = SittingOut };
  }

  /// <summary>
  /// The card moves from the partner's hand to the lone player's, back to six after the discard made with
  /// the ask, and play opens. A stream stored before the one-move exchange discards after this instead,
  /// so there the lone player still has to discard.
  /// </summary>
  public HossGame Apply(V1.PartnerCardGiven e)
  {
    var from = Player(e.PlayerId)!.Seat;
    var to = LoneSeat!.Value;
    var game = this with
    {
      Hands = Hands.ToDictionary(h => h.Key, IReadOnlyList<Card> (h) =>
        h.Key == from ? [.. h.Value.Where(c => c != e.Card)] : h.Key == to ? [.. h.Value, e.Card] : h.Value),
      ReceivedCard = e.Card,
    };
    return Discarded ? game.OpenPlay() : game with { CurrentSeat = to };
  }

  /// <summary>
  /// The lone player gets rid of a card together with the ask; the partner gives next. In a stream stored
  /// before the one-move exchange the discard follows the given card and opens play.
  /// </summary>
  public HossGame Apply(V1.CardDiscarded e)
  {
    var game = this with { Hands = Without(Player(e.PlayerId)!.Seat, e.Card), Discarded = true };
    return ReceivedCard is null ? game : game.OpenPlay();
  }

  /// <summary>Play opens with the bid winner leading the first trick; after a Hoss that is the lone player (decision 11).</summary>
  private HossGame OpenPlay()
  {
    var leader = WinningBid!.Seat;
    return this with { Stage = GameStage.Playing, TrickLeader = leader, CurrentSeat = leader, TrickPlays = [], TricksTaken = [] };
  }

  private IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Without(Seat seat, Card card) =>
    Hands.ToDictionary(h => h.Key, IReadOnlyList<Card> (h) => h.Key == seat ? [.. h.Value.Where(c => c != card)] : h.Value);

  /// <summary>
  /// The card goes from the hand to the trick. The hand's first card is led by whoever played it: the deciders
  /// only let the bid winner lead (decision 11), but a stream stored before 2026-12-13 had the player after the
  /// dealer lead, and it must replay as it was played.
  /// </summary>
  public HossGame Apply(V1.CardPlayed e)
  {
    var seat = Player(e.PlayerId)!.Seat;
    var opening = TricksTaken.Count == 0 && TrickPlays.Count == 0;
    var game = opening ? this with { TrickLeader = seat } : this;
    var trick = game.CurrentTrick!.With(seat, e.Card);
    return game with
    {
      Hands = Without(seat, e.Card),
      TrickPlays = trick.Plays,
      CurrentSeat = trick.NextToPlay,
    };
  }

  public HossGame Apply(V1.TrickWon e)
  {
    var trick = new TakenTrick(TrickLeader!.Value, TrickPlays, e.Seat);
    return this with
    {
      TricksTaken = [.. TricksTaken, trick],
      LastTrick = trick,
      TrickLeader = e.Seat,
      TrickPlays = [],
      CurrentSeat = e.Seat,
    };
  }

  /// <summary>
  /// The hand is over: the totals move on and so does the deal (rule 10). The hand's result and its last
  /// trick stay on the table until the next deal.
  /// </summary>
  public HossGame Apply(V1.HandScored e)
  {
    // A hand is always bid and trumped before it is scored; the guard only keeps a fold of arranged events total.
    var result = WinningBid is { } bid && Trump is { } trump
      ? new HandResult(HandNumber, bid, trump, LoneSeat, e.Points, TricksWonBy(Team.NorthSouth), TricksWonBy(Team.EastWest))
      : null;
    var history = WinningBid is { } won
      ? [.. History, new ScoredHand(HandNumber, Dealer ?? FirstDealer, won, TricksWonBy(won.Seat.Team),
          e.Team == Team.NorthSouth ? e.Points : 0, e.Team == Team.EastWest ? e.Points : 0, e.Totals)]
      : History;
    return (this with { Scores = e.Totals, LastHand = result, History = history, LastDeal = DealtThisHand() }).NextHand();
  }

  /// <summary>
  /// This hand as it was dealt, with its swap. Null for a hand whose deal the snapshot never saw (one dealt before the
  /// snapshot kept deals).
  /// </summary>
  private DealtHand? DealtThisHand() => Dealt.Count == Seat.Count
    ? new DealtHand(HandNumber, Dealer ?? FirstDealer, Dealt)
    {
      LoneSeat = LoneSeat, SittingOut = SittingOut, Ask = LoneSeat is null ? null : PartnerAsk, Given = LoneSeat is null ? null : ReceivedCard,
    }
    : null;

  public HossGame Apply(V1.GameWon e) => this with { Stage = GameStage.Finished, Winner = e.Team, CurrentSeat = null };

  public HossGame Apply(V1.RematchStarted e) => this with { RematchGameId = e.NewGameId };

  /// <summary>The seat keeps its cards and its place in the turn; it waits for a stand-in bot or its player.</summary>
  public HossGame Apply(V1.PlayerLeft e) => WithSeat(e.Seat, p => p with { Left = true });

  /// <summary>
  /// The bot plays the seat under the seat's own id (so every bid and card stays the seat's), with its own name. In the
  /// lobby it is the bot already there, at its new level.
  /// </summary>
  public HossGame Apply(V1.BotTookSeat e) => WithSeat(e.Seat, p => p with { Bot = e.Level, StandIn = e.Name });

  /// <summary>The player has the seat back, with whatever cards it holds now.</summary>
  public HossGame Apply(V1.PlayerReturned e) => WithSeat(e.Seat, p => p with { Left = false, Bot = null, StandIn = null });

  private HossGame WithSeat(Seat seat, Func<SeatedPlayer, SeatedPlayer> change) =>
    this with { Players = [.. Players.Select(p => p.Seat == seat ? change(p) : p)] };

  /// <summary>
  /// Clears the hand and passes the deal one seat clockwise (rule 10), ready for the next deal. The
  /// event that ends a hand (scoring) applies this. <see cref="LastTrick"/> and <see cref="LastHand"/>
  /// survive until the next deal.
  /// </summary>
  public HossGame NextHand()
  {
    var dealer = (Dealer ?? FirstDealer).Next();
    return this with
    {
      Stage = GameStage.ReadyToDeal, Dealer = dealer, CurrentSeat = dealer, Hands = new Dictionary<Seat, IReadOnlyList<Card>>(),
      Dealt = new Dictionary<Seat, IReadOnlyList<Card>>(),
      Bids = [], WinningBid = null, LoneSeat = null, SittingOut = null, PartnerAsk = null, ReceivedCard = null,
      Discarded = false, Trump = null, TrickLeader = null, TrickPlays = [], TricksTaken = [],
    };
  }

  /// <summary>Pure fold over the same Create/Apply methods. Error events are skipped (they have no Apply).</summary>
  public static HossGame Fold(HossGame? state, IEnumerable<object> events) =>
    events.Aggregate(state, (s, e) => (s, e) switch
    {
      (null, V1.GameCreated created) => Create(created),
      (null, _) => throw new InvalidOperationException($"A game stream must start with {nameof(V1.GameCreated)}, not {e.GetType().Name}."),
      (_, V1.PlayerJoined joined) => s.Apply(joined),
      (_, V2.PlayerJoinedV2 joined) => s.Apply(joined),
      (_, V1.BotSeated bot) => s.Apply(bot),
      (_, V1.PlayerReady ready) => s.Apply(ready),
      (_, V1.HandDealt dealt) => s.Apply(dealt),
      (_, V1.BidPlaced bid) => s.Apply(bid),
      (_, V1.BiddingWon won) => s.Apply(won),
      (_, V1.PlayingAlone alone) => s.Apply(alone),
      (_, V1.TrumpSelected trump) => s.Apply(trump),
      (_, V1.PartnerCardAsked asked) => s.Apply(asked),
      (_, V1.PartnerCardGiven given) => s.Apply(given),
      (_, V1.CardDiscarded discarded) => s.Apply(discarded),
      (_, V1.CardPlayed played) => s.Apply(played),
      (_, V1.TrickWon trick) => s.Apply(trick),
      (_, V1.HandScored scored) => s.Apply(scored),
      (_, V1.GameWon won) => s.Apply(won),
      (_, V1.RematchStarted rematch) => s.Apply(rematch),
      (_, V1.PlayerLeft left) => s.Apply(left),
      (_, V1.BotTookSeat standIn) => s.Apply(standIn),
      (_, V1.PlayerReturned back) => s.Apply(back),
      _ => s,
    })!;
}
