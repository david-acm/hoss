using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>Where a seat is drawn (SeatPosition: MudBlazor has its own Position), seen from the viewer: you at the bottom, your partner across the top.</summary>
public enum SeatPosition
{
  Bottom,
  Left,
  Top,
  Right,
}

/// <summary>One card spot in the trick area. <paramref name="Placeholder"/> is the empty "your card" spot; <paramref name="Ours"/>: played by the viewer's team.</summary>
public sealed record TrickSlot(SeatPosition Position, int Seat, string Label, Card? Card, string? Tag = null, bool Placeholder = false, bool Ours = false);

/// <summary>
/// One seat's spot on the felt while bids go round, where its card would be played: its latest <paramref name="Bid"/>
/// ("3", "HOSS", "DOUBLE HOSS", "PASS"), the high one crowned in its team's colour (<paramref name="Us"/>); or, for the
/// seat to bid, no bid and <paramref name="Next"/> ("YOUR BID", "BOB BIDS NEXT").
/// </summary>
public sealed record BidSlot(SeatPosition Position, int Seat, string Name, string? Bid, bool Passed = false, bool High = false, bool Us = false, string? Next = null);

/// <summary>A bid as the sheet lists it: "Ben 2", "Cy pass", with the winning one marked.</summary>
public sealed record BidLine(string Name, string Bid, bool High);

/// <summary>
/// The game as one viewer sees the table: seats relative to them (left is the next seat clockwise),
/// teams as US / THEM, the sorted hand, which cards are playable now and the short state lines.
/// The rules' results come from the server (docs/decisions/0010-server-sends-results.md): the cards and bids the viewer may
/// play (<see cref="GameResponse.LegalPlays"/>, <see cref="GameResponse.LegalBids"/>) and the seat winning the trick
/// (<see cref="GameResponse.WinningSeat"/>); what it still reads from <see cref="Trumps"/> only describes the table (the
/// suit led, the bars, the order of the hand), never decides a move.
/// Built fresh from each <see cref="GameResponse"/>; it holds no state of its own.
/// </summary>
public sealed class TableView
{
  public const int TricksPerHand = HandScore.TricksPerHand;

  private TableView(GameResponse game, int? playerId)
  {
    Game = game;
    Me = game.Players.FirstOrDefault(p => p.PlayerId == playerId);
    MySeat = Me?.Seat ?? 0;
    Us = new Seat(MySeat).Team;
    Hand = HandOrder.Sort(game.Hand, game.Trump);
    Playable = IsMyTurn ? game.LegalPlays.ToHashSet() : new HashSet<Card>();
  }

  public static TableView For(GameResponse game, int? playerId) => new(game, playerId);

  public GameResponse Game { get; }

  /// <summary>The viewer's player, or null for a spectator (who sees the table from seat 0).</summary>
  public PlayerView? Me { get; }

  /// <summary>The viewer sits at the table and plays: seated, and not someone who left the game.</summary>
  public bool Seated => Me is { Left: false };

  /// <summary>The viewer left the game: their seat waits for them, or a stand-in bot plays it, until they come back.</summary>
  public bool IsAway => Me is { Left: true };

  /// <summary>The seat's player left and no bot took it: the table stops at its move.</summary>
  public bool Waits(int seat) => At(seat) is { Left: true, Bot: null };

  /// <summary>The viewer may give a waiting seat to a bot: any person still at the table, while the game is in play.</summary>
  public bool CanReplace(int seat) => Me is { Left: false, Bot: null } && Waits(seat) && Stage is not (GameStage.Lobby or GameStage.Finished);

  public int MySeat { get; }

  public Team Us { get; }

  public Team Them => Us == Team.NorthSouth ? Team.EastWest : Team.NorthSouth;

  public GameStage Stage => Game.Stage;

  public Suit? Trump => Game.Trump;

  /// <summary>The trump the table shows (watermark, trump bands): during the swap and play, then the last hand's until the next deal.</summary>
  public Suit? TrumpShown => Stage switch
  {
    GameStage.Exchanging or GameStage.Playing => Trump,
    GameStage.ReadyToDeal => Game.LastHand?.Trump,
    _ => null,
  };

  /// <summary>The viewer's cards in table order (<see cref="HandOrder"/>).</summary>
  public IReadOnlyList<Card> Hand { get; }

  /// <summary>The cards the viewer may play right now, as the server sent them; empty when it isn't their turn to play.</summary>
  public IReadOnlySet<Card> Playable { get; }

  public PlayerView? At(int seat) => Game.Players.FirstOrDefault(p => p.Seat == seat);

  public SeatPosition PositionOf(int seat) => (SeatPosition)((seat - MySeat + Seat.Count) % Seat.Count);

  public int SeatAt(SeatPosition position) => (MySeat + (int)position) % Seat.Count;

  /// <summary>"You" for the viewer, otherwise the player's name.</summary>
  public string NameOf(int seat) => Seated && seat == MySeat ? "You" : At(seat)?.Name ?? $"Seat {seat}";

  public bool IsUs(int seat) => new Seat(seat).Team == Us;

  public string? PartnerName => At(SeatAt(SeatPosition.Top))?.Name;

  public int ScoreUs => Score(Us);

  public int ScoreThem => Score(Them);

  public int TricksUs => Tricks(Us);

  public int TricksThem => Tricks(Them);

  public bool IsSittingOut(int seat) => Game.SittingOut == seat;

  public bool IsDealer => Seated && Game.Dealer == MySeat;

  public bool IsTurn(int seat) => Game.CurrentSeat == seat && Stage is not (GameStage.Lobby or GameStage.Finished);

  public bool IsMyTurn => Seated && Stage == GameStage.Playing && Game.CurrentSeat == MySeat;

  /// <summary>The viewer won the bid and names trump now.</summary>
  public bool NamesTrump => Seated && Stage == GameStage.SelectingTrump && Game.WinningBid?.Seat == MySeat;

  /// <summary>Trick n of 6 while playing.</summary>
  public int TrickNumber => Math.Min(TricksPerHand, Game.TricksTaken.NorthSouth + Game.TricksTaken.EastWest + 1);

  /// <summary>The suit asked this trick (the led card's effective suit: the left bar asks for trump), or null.</summary>
  public Suit? Led => LedCard is { } led && Trump is { } trump ? Trumps.EffectiveSuit(led, trump) : null;

  /// <summary>The viewer holds the suit that was asked, so they must play it.</summary>
  public bool MustFollow => Led is { } led && Trump is { } trump && Hand.Any(c => Trumps.EffectiveSuit(c, trump) == led);

  /// <summary>The hint shown when an unplayable card is tapped: "Follow ♠".</summary>
  public string? FollowHint => MustFollow ? $"Follow {CardText.Symbol(Led!.Value)}" : null;

  /// <summary>What the bidding team needs: "NEED 4", "NEED ALL 6", or "THEY NEED 3"; null before bidding is won.</summary>
  public string? Need => Game.WinningBid is not { } won ? null
    : $"{(new Seat(won.Seat).Team == Us ? "" : "THEY ")}NEED {TricksNeeded(won.Bid)}";

  /// <summary>The bidding team's target as a sentence for the sheet: "You and Cy need 4 tricks."</summary>
  public string? NeedSentence
  {
    get
    {
      if (Game.WinningBid is not { } won)
        return null;
      if (won.Bid is Bid.Hoss or Bid.DoubleHoss)
        return won.Seat == MySeat && Seated ? "You play alone and need all 6." : $"{NameOf(won.Seat)} plays alone and needs all 6.";

      var partner = (won.Seat + 2) % Seat.Count;
      var names = Seated && partner == MySeat ? $"You and {NameOf(won.Seat)}" : $"{NameOf(won.Seat)} and {NameOf(partner)}";
      return $"{names} need {(int)won.Bid} trick{((int)won.Bid == 1 ? "" : "s")}.";
    }
  }

  /// <summary>The bids in the order they were made.</summary>
  public IReadOnlyList<BidLine> Bids => [.. Game.Bids.Select(b =>
    new BidLine(NameOf(b.Seat), BidText(b.Bid), Game.WinningBid is { } won && won.Seat == b.Seat && won.Bid == b.Bid))];

  /// <summary>Who bids in turn this hand, starting left of the dealer: "BEN → CY → DEE → YOU".</summary>
  public string? BidOrder => Game.Dealer is { } dealer
    ? string.Join(" → ", Enumerable.Range(1, Seat.Count).Select(i => NameOf((dealer + i) % Seat.Count).ToUpperInvariant()))
    : null;

  /// <summary>It is the viewer's turn to bid.</summary>
  public bool IsMyBid => Stage == GameStage.Bidding && IsTurnOfMe;

  /// <summary>The bids the viewer may make now, as the server sent them; empty when it isn't their bid.</summary>
  public IReadOnlyList<Bid> LegalBids => IsMyBid ? Game.LegalBids : [];

  /// <summary>The highest bid so far, or null while everyone has passed.</summary>
  public BidView? HighBid => Game.Bids.Where(b => b.Bid != Bid.Pass).MaxBy(b => b.Bid);

  /// <summary>
  /// Each seat's latest bid as a card in its spot on the felt, in bidding order (from left of the dealer), the high bid
  /// crowned; while bids go round the seat to bid has an empty spot instead. Once bidding is over: every bid, the
  /// winning one crowned, for gathering to the winner (<see cref="BidsGatherTo"/>). None outside a hand.
  /// </summary>
  public IReadOnlyList<BidSlot> BidSlots
  {
    get
    {
      if (Stage is not (GameStage.Bidding or GameStage.SelectingTrump or GameStage.Exchanging or GameStage.Playing) || Game.Dealer is not { } dealer)
        return [];

      var high = Game.WinningBid ?? HighBid;
      var next = Stage == GameStage.Bidding ? Game.CurrentSeat : null;
      var slots = new List<BidSlot>();
      foreach (var seat in Enumerable.Range(1, Seat.Count).Select(i => (dealer + i) % Seat.Count))
      {
        if (seat == next)
          slots.Add(new BidSlot(PositionOf(seat), seat, Upper(seat), null, Next: Seated && seat == MySeat ? "YOUR BID" : $"{Upper(seat)} BIDS NEXT"));
        else if (Game.Bids.LastOrDefault(b => b.Seat == seat) is { } bid)
        {
          var crowned = high is { } h && h.Seat == seat && h.Bid == bid.Bid;
          slots.Add(new BidSlot(PositionOf(seat), seat, Upper(seat), BidWord(bid.Bid), Passed: bid.Bid == Bid.Pass,
            High: crowned, Us: crowned && IsUs(seat)));
        }
      }

      return slots;
    }
  }

  /// <summary>Where the bid cards are gathered once bidding is over: the bid winner's side; null while bids go round.</summary>
  public SeatPosition? BidsGatherTo => Stage != GameStage.Bidding && Game.WinningBid is { } won ? PositionOf(won.Seat) : null;

  private static string BidWord(Bid bid) => bid switch
  {
    Bid.Pass => "PASS",
    Bid.Hoss => "HOSS",
    Bid.DoubleHoss => "DOUBLE HOSS",
    _ => ((int)bid).ToString(),
  };

  /// <summary>The bid winner's small tag once the bids are gathered, for the rest of the hand: "bid 4"; null for the other seats.</summary>
  public string? WinningBidTag(int seat) =>
    Stage is GameStage.SelectingTrump or GameStage.Exchanging or GameStage.Playing && Game.WinningBid is { } won && won.Seat == seat
      ? $"bid {BidText(won.Bid)}"
      : null;

  /// <summary>The cards on the table: the trick in progress, or (between tricks) the one just taken.</summary>
  public IReadOnlyList<TrickSlot> TrickSlots
  {
    get
    {
      if (Stage != GameStage.Playing)
        return [];

      var current = Game.CurrentTrick;
      if (current is { Plays.Count: 0 } && Game.LastTrick is { } last)
        return [.. last.Plays.Select(p => Slot(p, last.Leader, p.Seat == last.WonBy ? "WON" : null))];

      var winning = WinningSeat;
      var slots = CurrentPlays.Select(p => Slot(p, current!.Leader, p.Seat == winning ? "WINNING" : null)).ToList();
      if (IsMyTurn && CurrentPlays.Count > 0)
        slots.Add(new TrickSlot(SeatPosition.Bottom, MySeat, "YOU", Card: null, Placeholder: true, Ours: true));
      return slots;
    }
  }

  /// <summary>The last trick taken, laid out around the viewer like the table, the card that took it tagged WON.</summary>
  public IReadOnlyList<TrickSlot> LastTrickSlots => Game.LastTrick is { } last
    ? [.. last.Plays.Select(p => Slot(p, last.Leader, p.Seat == last.WonBy ? "WON" : null))]
    : [];

  /// <summary>Who took the last trick, and with what: "Ben won with A♣"; null before the first is taken.</summary>
  public string? LastTrickWinner => Game.LastTrick is { WonBy: { } seat } last && last.Plays.FirstOrDefault(p => p.Seat == seat) is { } play
    ? $"{NameOf(seat)} won with {CardText.Short(play.Card)}"
    : null;

  /// <summary>True while the table shows the trick just taken (the new one has no card yet).</summary>
  public bool ShowingLastTrick => Stage == GameStage.Playing && Game.CurrentTrick is { Plays.Count: 0 } && Game.LastTrick is not null;

  /// <summary>
  /// The one line above the hand: on your move exactly what to do ("YOUR BID", "PICK A CARD TO PLAY"), otherwise
  /// whom the table waits for ("Waiting for Dee to bid").
  /// </summary>
  public string Status => Stage switch
  {
    GameStage.Lobby => "WAITING FOR PLAYERS",
    GameStage.Finished => Game.Winner == Us ? "WE WON THE GAME" : "THEY WON THE GAME",
    _ when IsAway => At(MySeat) is { Bot: not null } standIn ? $"YOU LEFT · {standIn.Name.ToUpperInvariant()} PLAYS YOUR SEAT" : "YOU LEFT THE GAME",
    _ when Game.CurrentSeat is { } seat && Waits(seat) => $"{Upper(seat)} LEFT · WAITING FOR A BOT",
    _ when IsMyMove => YourMove,
    GameStage.Playing when Seated && IsSittingOut(MySeat) => "YOU SIT OUT THIS HAND",
    _ => WaitingFor,
  };

  private string YourMove => Stage switch
  {
    GameStage.Bidding => "YOUR BID",
    GameStage.SelectingTrump => "NAME TRUMP",
    GameStage.Exchanging => IsAskingPartner ? "PICK A CARD TO GIVE UP" : $"GIVE A CARD TO {LoneName}",
    GameStage.Playing => "PICK A CARD TO PLAY",
    _ => Game.LastHand is null ? "DEAL" : "NEXT HAND",
  };

  private string WaitingFor => (Stage == GameStage.ReadyToDeal ? Game.Dealer : Game.CurrentSeat, Stage) switch
  {
    ({ } seat, GameStage.Bidding) => $"Waiting for {NameOf(seat)} to bid",
    ({ } seat, GameStage.SelectingTrump) => $"Waiting for {NameOf(seat)} to name trump",
    ({ } seat, GameStage.Exchanging) => $"Waiting for {NameOf(seat)} to swap",
    ({ } seat, GameStage.Playing) => $"Waiting for {NameOf(seat)} to play",
    ({ } seat, GameStage.ReadyToDeal) => $"Waiting for {NameOf(seat)} to deal",
    _ => "",
  };

  /// <summary>The table waits on the viewer: their bid, naming trump, their side of the swap, their card, or their deal.</summary>
  public bool IsMyMove => IsMyTurn || IsMyBid || NamesTrump || IsAskingPartner || IsGivingCard || (Stage == GameStage.ReadyToDeal && IsDealer);

  /// <summary>The second, smaller line: who is winning the trick in progress, else what the move needs ("Beat 3", "Follow ♠").</summary>
  public string? StatusDetail => Stage switch
  {
    GameStage.Playing when WinningLine is { } winning => winning,
    GameStage.Playing when IsMyTurn => FollowHint,
    GameStage.Bidding when IsMyBid => HighBid switch
    {
      { Bid: Bid.Hoss } => "Overcall or pass",
      { } high => $"Beat {(int)high.Bid}",
      _ when IsDealer && Game.Bids.Count > 0 => "Everyone passed. You must bid.",
      _ => null,
    },
    _ => null,
  };

  /// <summary>The seat whose card wins the trick in progress so far (the server's <see cref="GameResponse.WinningSeat"/>), shown once two cards are down.</summary>
  public int? WinningSeat => Stage == GameStage.Playing && CurrentPlays.Count >= 2
    ? Game.WinningSeat
    : null;

  /// <summary>"Your team is winning this trick" when you or your partner hold it, else "Dee is winning with A♠".</summary>
  public string? WinningLine => WinningSeat is not { } seat ? null
    : Seated && IsUs(seat) ? "Your team is winning this trick"
    : CurrentPlays.FirstOrDefault(p => p.Seat == seat) is { } play ? $"{NameOf(seat)} is winning with {CardText.Short(play.Card)}" : null;

  /// <summary>
  /// The server's advice for your move (Hard's judgment and a reason code, docs/decisions/0010-server-sends-results.md):
  /// only when the page asked for it (Guided mode, LEARN TO PLAY) and only on your move; null otherwise. The app words it.
  /// </summary>
  public Advice? Advice => IsMyMove ? Game.Advice : null;

  /// <summary>
  /// On your turn with your partner winning the trick: the cards you may play that would take it from them, as the
  /// server's advice tags them (Guided mode hints them). Empty otherwise.
  /// </summary>
  public IReadOnlySet<Card> BeatsPartner => IsMyTurn && Advice is { } advice ? advice.BeatsPartner.ToHashSet() : new HashSet<Card>();

  /// <summary>The lone player (Hoss or Double Hoss) still to answer the swap: ask (the best trump unless they choose otherwise) and give up a card, or skip.</summary>
  public bool IsAskingPartner => Seated && Stage == GameStage.Exchanging && Game.LoneSeat == MySeat && Game.PartnerAsk is null;

  /// <summary>What the lone player asks their partner for unless they choose otherwise: the best trump.</summary>
  public PartnerAsk? DefaultAsk => Trump is { } trump ? new PartnerAsk(PartnerCardRequest.BestOf, trump) : null;

  /// <summary>The partner sitting out, asked for a card and now to give one (any card: the ask is a request).</summary>
  public bool IsGivingCard => Seated && Stage == GameStage.Exchanging && Game.SittingOut == MySeat
    && Game.PartnerAsk is not null && Game.CurrentSeat == MySeat;

  /// <summary>The partner's card that best answers the ask (pre-selected, only a suggestion): the strongest of the
  /// suit asked (its effective suit, so the left bar counts as trump), or the strongest card; null if none matches.</summary>
  public Card? SuggestedGift => Game.PartnerAsk is not { } ask || Trump is not { } trump ? null : ask.Request switch
  {
    PartnerCardRequest.BestOf => Hand.Where(c => Trumps.EffectiveSuit(c, trump) == ask.Suit).MaxBy(c => Trumps.Strength(c, trump)),
    PartnerCardRequest.BestCard => Hand.MaxBy(c => Trumps.Strength(c, trump)),
    _ => null,
  };

  /// <summary>The tag on the suggested card: "BEST ♠" or "BEST CARD".</summary>
  public string? AskTag => Game.PartnerAsk switch
  {
    { Request: PartnerCardRequest.BestOf, Suit: { } suit } => $"BEST {CardText.Symbol(suit)}",
    { Request: PartnerCardRequest.BestCard } => "BEST CARD",
    _ => null,
  };

  /// <summary>The lone player's name for headings: "ANA", or "YOU".</summary>
  public string LoneName => Upper(Game.LoneSeat);

  /// <summary>The partner who sits out: "Cy" (or "you").</summary>
  public string SittingOutName => Game.SittingOut is { } seat ? (Seated && seat == MySeat ? "you" : NameOf(seat)) : "";

  /// <summary>The swap heading for those waiting: "ANA PLAYS ALONE", "ANA PLAYS DOUBLE HOSS", "YOU PLAY ALONE".</summary>
  public string SwapTitle
  {
    get
    {
      var you = Seated && Game.LoneSeat == MySeat;
      var how = Game.WinningBid?.Bid == Bid.DoubleHoss ? "DOUBLE HOSS" : "ALONE";
      return $"{LoneName} {(you ? "PLAY" : "PLAYS")} {how}";
    }
  }

  /// <summary>Where the swap stands: "Deciding on a swap with Cy", "Asked Cy for the best ♠".</summary>
  public string SwapLine => Game.PartnerAsk switch
  {
    null => $"Deciding on a swap with {SittingOutName}",
    { Request: PartnerCardRequest.BestOf, Suit: { } suit } => $"Asked {SittingOutName} for the best {CardText.Symbol(suit)}",
    _ => $"Asked {SittingOutName} for the best card",
  };

  /// <summary>A tag for a card in the viewer's hand: the lone player's card from their partner reads "FROM CY".</summary>
  public string? TagOf(Card card) =>
    Seated && Game.LoneSeat == MySeat && Game.ReceivedCard == card && Game.SittingOut is { } partner
      ? $"FROM {NameOf(partner).ToUpperInvariant()}"
      : null;

  public static string BidText(Bid bid) => bid switch
  {
    Bid.Pass => "pass",
    Bid.Hoss => "Hoss",
    Bid.DoubleHoss => "Double Hoss",
    _ => ((int)bid).ToString(),
  };

  public static string SuitName(Suit suit) => suit.ToString();

  private bool IsTurnOfMe => Seated && Game.CurrentSeat == MySeat;

  private Card? LedCard => Game.CurrentTrick?.Plays.FirstOrDefault()?.Card;

  /// <summary>The cards played to the trick in progress, in play order (none between tricks).</summary>
  public IReadOnlyList<PlayView> CurrentPlays => Game.CurrentTrick?.Plays ?? [];

  private TrickSlot Slot(PlayView play, int leader, string? tag) =>
    new(PositionOf(play.Seat), play.Seat, NameOf(play.Seat).ToUpperInvariant() + (play.Seat == leader ? " · LED" : ""), play.Card, tag, Ours: IsUs(play.Seat));

  private string Upper(int? seat) => seat is { } s ? NameOf(s).ToUpperInvariant() : "";

  private int Score(Team team) => team == Team.NorthSouth ? Game.Scores.NorthSouth : Game.Scores.EastWest;

  private int Tricks(Team team) => team == Team.NorthSouth ? Game.TricksTaken.NorthSouth : Game.TricksTaken.EastWest;

  private static string TricksNeeded(Bid bid) => bid is Bid.Hoss or Bid.DoubleHoss ? $"ALL {TricksPerHand}" : ((int)bid).ToString();
}
