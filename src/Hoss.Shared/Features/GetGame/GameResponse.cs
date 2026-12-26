using Hoss.Domain;

namespace Hoss.Features.GetGame;

/// <summary>
/// One viewer's view of the game: <see cref="Hand"/> holds the viewer's own cards and nothing else; every
/// seat shows only how many cards it holds. Without a viewer the hand is empty.
/// </summary>
public record GameResponse(int GameId, IReadOnlyList<PlayerView> Players, bool EveryoneReady, IReadOnlyList<Card> Hand)
{
  /// <summary>
  /// The game stream's version this view was read at: a later view has a higher one, so a client that gets
  /// replies out of order keeps the newest.
  /// </summary>
  public long Version { get; init; }

  public GameStage Stage { get; init; }

  public int HandNumber { get; init; }

  public int? Dealer { get; init; }

  /// <summary>
  /// Whose move it is. After a Hoss the other three players may answer (<see cref="AskedSeats"/>): each of them reads their own seat
  /// here, so an app that knows only this field offers them their bid; everyone else, and the push, reads the first of them.
  /// </summary>
  public int? CurrentSeat { get; init; }

  /// <summary>
  /// While bidding, every seat asked to bid now: one as the bids go round, and after a Hoss each other player
  /// still to answer. Empty outside bidding. Public: the same in every view and the push.
  /// </summary>
  public IReadOnlyList<int> AskedSeats { get; init; } = [];

  /// <summary>
  /// While a Hoss waits for answers: how many seconds its players have, from the Hoss, for the bar that runs out
  /// (docs/hoss-answer-time.md). Null otherwise, and when there is no limit. Public: the same in every view and the push.
  /// </summary>
  public int? AnswerSeconds { get; init; }

  public IReadOnlyList<BidView> Bids { get; init; } = [];

  public BidView? WinningBid { get; init; }

  public ScoresView Scores { get; init; } = new(0, 0);

  /// <summary>The seat playing alone this hand (Hoss or Double Hoss), or null.</summary>
  public int? LoneSeat { get; init; }

  /// <summary>The lone player's partner, who sits out this hand, or null.</summary>
  public int? SittingOut { get; init; }

  /// <summary>The trump this hand, once named.</summary>
  public Suit? Trump { get; init; }

  /// <summary>The trick in progress (null outside play).</summary>
  public TrickView? CurrentTrick { get; init; }

  /// <summary>The last completed trick, with who took it. Still shown after the hand ends, until the next deal.</summary>
  public TrickView? LastTrick { get; init; }

  /// <summary>How the last hand went, shown from its scoring until the next deal.</summary>
  public HandResultView? LastHand { get; init; }

  /// <summary>What the lone player asked their partner for this hand (everyone hears it), or null.</summary>
  public PartnerAsk? PartnerAsk { get; init; }

  /// <summary>The card the partner gave the lone player: shown only to those two, null for everyone else.</summary>
  public Card? ReceivedCard { get; init; }

  /// <summary>Tricks each team has taken this hand (each seat's count is on <see cref="PlayerView.Tricks"/>).</summary>
  public TricksView TricksTaken { get; init; } = new(0, 0);

  /// <summary>The team that won the game, once it is over.</summary>
  public Team? Winner { get; init; }

  /// <summary>The next game's code, once a player started the rematch of this finished game.</summary>
  public int? RematchGameId { get; init; }

  /// <summary>Every scored hand so far, in order: the same for every viewer (nothing in it is hidden).</summary>
  public IReadOnlyList<HandHistoryView> History { get; init; } = [];

  /// <summary>
  /// Tonight's series: this game's place in its chain of rematches and the games each team has won in it (this one
  /// included once it is won). Null for a game that is not a rematch. Read only in the lobby and once the game is
  /// finished (the screens that show it); null in between. The same for every viewer.
  /// </summary>
  public SeriesView? Series { get; init; }

  /// <summary>
  /// The last scored hand as it was dealt, every seat's cards and the Hoss swap (SEE THE HANDS): from its scoring until
  /// the next deal, the same for every viewer. Never the hand in play.
  /// </summary>
  public DealView? LastDeal { get; init; }

  /// <summary>
  /// The cards the viewer may play now, by the follow-suit rule (rule 7, the left bar counting as trump): in the viewer's
  /// own view, on their move to play; empty otherwise, and always empty in the push (docs/decisions/0010-server-sends-results.md).
  /// The app takes taps only of these.
  /// </summary>
  public IReadOnlyList<Card> LegalPlays { get; init; } = [];

  /// <summary>
  /// The cards the viewer will be able to play when their turn comes in the trick in progress (rule 7): in the viewer's own
  /// view, once the trick's first card is down and while they are still to play to it, so the app can gray out the others and
  /// let them choose a card early. Empty otherwise (on their move <see cref="LegalPlays"/> says it; before a card is led
  /// nothing is ruled out), and always empty in the push (docs/decisions/0010-server-sends-results.md).
  /// </summary>
  public IReadOnlyList<Card> NextPlays { get; init; } = [];

  /// <summary>The bids the viewer may make now, lowest first (rules 4 and 5): in the viewer's own view, on their bid; empty otherwise and in the push.</summary>
  public IReadOnlyList<Bid> LegalBids { get; init; } = [];

  /// <summary>The seat whose card wins the trick in progress so far, once a card is down; null otherwise. Public: in every view and the push.</summary>
  public int? WinningSeat { get; init; }

  /// <summary>
  /// The advice for the viewer's own move (<see cref="GetGame.Advice"/>): only when the read asks for it
  /// (<c>?advice=true</c>), in the seat's own view, on its move. Null otherwise, and always in the push.
  /// </summary>
  public Advice? Advice { get; init; }

  /// <summary>
  /// On a <c>GameChanged</c> push only: the W3C <c>traceparent</c> of the move that caused it, so each screen's re-read
  /// joins that move's trace (docs/telemetry.md). Null on a read, and when the server records no trace. Older apps
  /// ignore it.
  /// </summary>
  public string? TraceParent { get; init; }
}

public record PlayerView(int PlayerId, string Name, Team Team, int Seat, bool Ready, int Cards)
{
  /// <summary>Tricks this seat has taken this hand.</summary>
  public int Tricks { get; init; }

  /// <summary>The bot's level when a bot sits here (a stand-in for a player who left too); null for a person.</summary>
  public BotLevel? Bot { get; init; }

  /// <summary>
  /// The person who holds this seat left the game. With no <see cref="Bot"/> the seat waits and play stops at its
  /// move; with one, a stand-in bot plays it under its own <see cref="Name"/> until the person comes back.
  /// </summary>
  public bool Left { get; init; }
}

public record PlayView(int Seat, Card Card);

public record TrickView(int Leader, IReadOnlyList<PlayView> Plays, int? WonBy);

public record TricksView(int NorthSouth, int EastWest);

public record BidView(int PlayerId, int Seat, Bid Bid);

public record ScoresView(int NorthSouth, int EastWest);

/// <param name="BiddingTeam">The only team whose score changed (rule 2).</param>
/// <param name="Tricks">Tricks each team took in that hand.</param>
public record HandResultView(int HandNumber, BidView WinningBid, Team BiddingTeam, Suit Trump, int? LoneSeat, int Points, TricksView Tricks);

/// <summary>One scored hand as the history lists it.</summary>
/// <param name="Bidder">The winning bidder's seat; <paramref name="BiddingTeam"/> is their team.</param>
/// <param name="BidderTricks">Tricks the bidding team took.</param>
/// <param name="Totals">The game score after this hand.</param>
public record HandHistoryView(
  int HandNumber, int Dealer, int Bidder, Team BiddingTeam, Bid Bid, int BidderTricks, int NorthSouthPoints, int EastWestPoints, ScoresView Totals);

/// <summary>"GAME 3 · US 2 – THEM 0": <paramref name="Game"/> is this game's number in the series (the first game is 1).</summary>
public record SeriesView(int Game, int NorthSouth, int EastWest);

/// <summary>A scored hand as it was dealt: every seat's six cards (before any swap), and the swap if one was made.</summary>
public record DealView(int HandNumber, int Dealer, IReadOnlyList<SeatCardsView> Hands)
{
  /// <summary>The Hoss exchange of that hand, or null when nobody went alone.</summary>
  public SwapView? Swap { get; init; }
}

public record SeatCardsView(int Seat, IReadOnlyList<Card> Cards);

/// <summary>A lone player's exchange: what they asked for and the card their partner gave (null after a skip). Never the discard.</summary>
public record SwapView(int LoneSeat, int Partner, PartnerAsk Ask, Card? Given);
