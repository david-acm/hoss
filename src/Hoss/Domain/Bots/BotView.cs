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
  public IReadOnlyList<Domain.Bid> LegalBids => BidRules.Legal(Seat == Dealer, Bids.Select(b => b.Bid));

  /// <summary>Its partner's Hoss or Double Hoss stands so far; a Double Hoss from this seat would take it from them (rule 5).</summary>
  public bool PartnerGoesAlone =>
    Bids.Any(b => b.Bid == Domain.Bid.Hoss) && BidOrder.Winner(Bids).Seat is var alone && alone != Seat && alone.Team == Team;

  /// <summary>The cards this seat may play to the trick now (follow suit if it can).</summary>
  public IReadOnlyList<Card> LegalPlays => Trick?.LegalPlays(Hand) ?? [];

  /// <summary>What <paramref name="seat"/> has to decide now, or null when it is not its move.</summary>
  public static BotDecision? DecisionFor(HossGame game, Seat seat)
  {
    if (!game.ToMove.Contains(seat))
      return null;

    return game.Stage switch
    {
      GameStage.ReadyToDeal => BotDecision.Deal,
      GameStage.Bidding => BotDecision.Bid,
      GameStage.SelectingTrump => BotDecision.NameTrump,
      GameStage.Exchanging when seat == game.LoneSeat && game.PartnerAsk is null => BotDecision.AskPartner,
      GameStage.Exchanging when seat == game.SittingOut && game.ReceivedCard is null => BotDecision.GiveCard,
      GameStage.Playing => BotDecision.Play,
      _ => null,
    };
  }

  /// <summary>The seat's view when it has a move to make; null otherwise.</summary>
  public static BotView? For(HossGame game, Seat seat) =>
    DecisionFor(game, seat) is { } decision
      ? new BotView(seat, decision, HandOf(game, seat))
      {
        HandNumber = game.HandNumber,
        Dealer = game.Dealer ?? HossGame.FirstDealer,
        Bids = game.Bids,
        WinningBid = game.WinningBid,
        Trump = game.Trump,
        LoneSeat = game.LoneSeat,
        SittingOut = game.SittingOut,
        PartnerAsk = game.PartnerAsk,
        ReceivedCard = seat == game.LoneSeat || seat == game.SittingOut ? game.ReceivedCard : null,
        Trick = game.CurrentTrick,
        TricksTaken = game.TricksTaken,
        Scores = game.Scores,
        CardCounts = Seat.All.ToDictionary(s => s, s => HandOf(game, s).Count),
      }
      : null;

  private static IReadOnlyList<Card> HandOf(HossGame game, Seat seat) =>
    game.Hands.TryGetValue(seat, out var cards) ? cards : [];
}
