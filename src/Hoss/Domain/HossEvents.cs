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

    /// <summary>A seated player declared themselves ready to play.</summary>
    public record PlayerReady(PlayerId PlayerId);

    /// <summary>
    /// The dealer dealt hand <paramref name="HandNumber"/> (1, 2, ...): every seat's six cards, recorded
    /// so replay never reshuffles. Bidding opens left of the dealer.
    /// </summary>
    public record HandDealt(int HandNumber, Seat Dealer, IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Hands);

    /// <summary>A player bid (Pass is a bid). The turn moves one seat clockwise.</summary>
    public record BidPlaced(PlayerId PlayerId, Bid Bid);

    /// <summary>All four have bid; the highest bidder won and names trump next.</summary>
    public record BiddingWon(PlayerId PlayerId, Bid Bid);

    /// <summary>
    /// Follows a <see cref="BiddingWon"/> with Hoss or Double Hoss: the winner goes alone and their partner,
    /// in <paramref name="SittingOut"/>, sits out the hand (rules 5 and 7).
    /// </summary>
    public record PlayingAlone(PlayerId PlayerId, Seat SittingOut);
  }
}
