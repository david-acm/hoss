namespace Hoss.Domain;

// The persisted contract: one stream per game ("hoss-{code}"), folded by HossGame. Events stay in the
// shared kernel (not in the slice that emits them) because HossGame — the innermost layer — folds them.
// Never change a stored V1 record: add a V2 next to it and teach HossGame to fold both.
public static class HossEvents
{
  public static class V1
  {
    /// <summary>An empty lobby was opened under this game code.</summary>
    public record GameCreated(GameId GameId);

    /// <summary>A player sat down at the lowest free seat of the team they chose.</summary>
    public record PlayerJoined(PlayerId PlayerId, string Name, Team Team, Seat Seat);

    /// <summary>
    /// A bot sat down at the lowest free seat of <paramref name="Team"/>, playing at <paramref name="Level"/>.
    /// A bot is ready the moment it is seated: no <see cref="PlayerReady"/> follows.
    /// </summary>
    public record BotSeated(PlayerId PlayerId, string Name, Team Team, Seat Seat, BotLevel Level);

    /// <summary>A seated player declared themselves ready to play.</summary>
    public record PlayerReady(PlayerId PlayerId);

    /// <summary>
    /// The dealer dealt hand <paramref name="HandNumber"/> (1, 2, ...): every seat's six cards, recorded
    /// so replay never reshuffles. Bidding opens left of the dealer.
    /// </summary>
    public record HandDealt(int HandNumber, Seat Dealer, IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Hands);

    /// <summary>A player bid (Pass is a bid). <see cref="BidOrder"/> says who may bid next.</summary>
    public record BidPlaced(PlayerId PlayerId, Bid Bid)
    {
      /// <summary>
      /// On a Hoss: how many seconds the others had to answer it, as set when it was called (docs/hoss-answer-time.md), 0 for no
      /// limit. Null on every other bid, and on a Hoss stored before this was kept (2026-12-25): the default.
      /// </summary>
      public int? AnswerSeconds { get; init; }
    }

    /// <summary>Nobody is left to bid; the highest bidder won and names trump next.</summary>
    public record BiddingWon(PlayerId PlayerId, Bid Bid);

    /// <summary>
    /// Follows a <see cref="BiddingWon"/> with Hoss or Double Hoss: the winner goes alone and their partner,
    /// in <paramref name="SittingOut"/>, sits out the hand (rules 5 and 7).
    /// </summary>
    public record PlayingAlone(PlayerId PlayerId, Seat SittingOut);

    /// <summary>The bid winner named trump. Unless they play alone, play opens with them leading (decision 11).</summary>
    public record TrumpSelected(PlayerId PlayerId, Suit Trump);

    /// <summary>
    /// The lone player answered the exchange (rules 7, 8): <see cref="PartnerCardRequest.Skip"/> opens play
    /// at once; otherwise <see cref="CardDiscarded"/> follows in the same move and the partner who sits out
    /// gives a card next. <paramref name="Suit"/> is set only for <see cref="PartnerCardRequest.BestOf"/>.
    /// </summary>
    public record PartnerCardAsked(PlayerId PlayerId, PartnerCardRequest Request, Suit? Suit);

    /// <summary>
    /// The partner who sits out (<paramref name="PlayerId"/>) handed <paramref name="Card"/> to the lone player,
    /// back to six cards. Play opens with the lone player leading (decision 11).
    /// </summary>
    public record PartnerCardGiven(PlayerId PlayerId, Card Card);

    /// <summary>
    /// The lone player discarded <paramref name="Card"/> face down, in the same move as asking for the
    /// partner's card (rule 7). Streams stored before that rule hold it after <see cref="PartnerCardGiven"/>,
    /// where it brought the lone player back to six and opened play.
    /// </summary>
    public record CardDiscarded(PlayerId PlayerId, Card Card);

    /// <summary>A player played a card to the current trick.</summary>
    public record CardPlayed(PlayerId PlayerId, Card Card);

    /// <summary>The trick is complete and <paramref name="Seat"/> took it; that seat leads the next trick.</summary>
    public record TrickWon(Seat Seat);

    /// <summary>
    /// The hand is over, after the sixth trick or as soon as the bidding team was set (decision 12): the bidding
    /// team scored <paramref name="Points"/> (rules 1–3, 5; defenders score 0) and the game totals are now
    /// <paramref name="Totals"/>. The deal moves one seat clockwise.
    /// </summary>
    public record HandScored(Team Team, int Points, GameScore Totals);

    /// <summary>The team reached 31 or more (rule 9). The game is over.</summary>
    public record GameWon(Team Team);

    /// <summary>
    /// The game is over and a seated player started the next one: <paramref name="NewGameId"/> is a new
    /// stream with the same four players in the same seats, back in the lobby. Recorded once per game.
    /// </summary>
    public record RematchStarted(GameId NewGameId);

    /// <summary>
    /// A person left a game in play (docs/decisions/0004-leaving-a-game.md). Their seat keeps its cards and
    /// waits: play stops when it is that seat's move until a bot takes it (<see cref="BotTookSeat"/>) or the
    /// player comes back (<see cref="PlayerReturned"/>).
    /// </summary>
    public record PlayerLeft(PlayerId PlayerId, Seat Seat);

    /// <summary>
    /// A person still at the table (<paramref name="By"/>) gave the seat of a player who left to a bot named
    /// <paramref name="Name"/> at <paramref name="Level"/>. The bot plays the seat's cards from now on.
    /// In the lobby: <paramref name="By"/> changed the level of the bot that sits there, under the name it had.
    /// </summary>
    public record BotTookSeat(Seat Seat, string Name, BotLevel Level, PlayerId By);

    /// <summary>The player who left came back to their seat (and its cards); a bot playing it steps out.</summary>
    public record PlayerReturned(PlayerId PlayerId, Seat Seat);
  }

  public static class V2
  {
    /// <summary>
    /// A person sat down at the lowest free seat of the team they chose, holding the seat token whose SHA-256 is
    /// <paramref name="SeatTokenHash"/> (docs/decisions/0005-seat-tokens.md). Replaces <see cref="V1.PlayerJoined"/>,
    /// which streams stored before seat tokens still hold (a seat with no token). The distinct type name keeps
    /// Polecat's event alias (<c>player_joined_v2</c>) apart from V1's.
    /// </summary>
    public record PlayerJoinedV2(PlayerId PlayerId, string Name, Team Team, Seat Seat, string? SeatTokenHash);
  }
}
