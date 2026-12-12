namespace Hoss.Domain.Bots;

/// <summary>
/// One seat's legal knowledge of the game, and the only thing a strategy decides from: its own cards and
/// what is public (bids, trump, the exchange request, the cards played, scores, card counts). Never another
/// seat's hand. The card a partner gives in the exchange is known only to the lone player and that partner.
/// </summary>
public sealed record BotView(Seat Seat, BotDecision Decision, IReadOnlyList<Card> Hand)
{
  public int HandNumber { get; init; }

  public Seat Dealer { get; init; }

  /// <summary>This hand's bids so far, in bidding order.</summary>
  public IReadOnlyList<PlacedBid> Bids { get; init; } = [];

  public PlacedBid? WinningBid { get; init; }

  public Suit? Trump { get; init; }

  public Seat? LoneSeat { get; init; }

  public Seat? SittingOut { get; init; }

  public PartnerAsk? PartnerAsk { get; init; }

  /// <summary>The card the partner gave in the exchange, only when this seat is the lone player or that partner.</summary>
  public Card? ReceivedCard { get; init; }

  /// <summary>The trick in progress (null outside play).</summary>
  public Trick? Trick { get; init; }

  /// <summary>This hand's completed tricks: every card in them was played face up.</summary>
  public IReadOnlyList<TakenTrick> TricksTaken { get; init; } = [];

  public GameScore Scores { get; init; } = GameScore.Zero;

  /// <summary>How many cards each seat holds.</summary>
  public IReadOnlyDictionary<Seat, int> CardCounts { get; init; } = new Dictionary<Seat, int>();

  public Team Team => Seat.Team;

  /// <summary>The bids this seat may make now (<see cref="BidRules.Legal"/>).</summary>
  public IReadOnlyList<Domain.Bid> LegalBids => throw new NotImplementedException();

  /// <summary>The cards this seat may play to the trick now (follow suit if it can).</summary>
  public IReadOnlyList<Card> LegalPlays => throw new NotImplementedException();

  /// <summary>What <paramref name="seat"/> has to decide now, or null when it is not its move.</summary>
  public static BotDecision? DecisionFor(HossGame game, Seat seat) => throw new NotImplementedException();

  /// <summary>The seat's view when it has a move to make; null otherwise.</summary>
  public static BotView? For(HossGame game, Seat seat) => throw new NotImplementedException();
}
