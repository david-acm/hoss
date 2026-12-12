using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

// Hand 1: Bob deals, Cid (NS, seat 2) bids One with Spades trump; in SpadesHand each team takes 3 tricks.
public class HossGameHistoryShould
{
  private static readonly object[] FirstHandOver =
    [.. PlayingSpades, .. SpadesTricks(6), new V1.HandScored(Team.NorthSouth, 3, new GameScore(3, 0))];

  private static readonly ScoredHand FirstHand =
    new(1, Dealer: new Seat(1), new PlacedBid(Cid, new Seat(2), Bid.One), BidderTricks: 3, NorthSouthPoints: 3, EastWestPoints: 0,
      Totals: new GameScore(3, 0));

  /// <summary>Hand 2: Cid deals, Dee (EW, seat 3) wins with Two, names Hearts and is set without a trick.</summary>
  private static readonly object[] SecondHandSet =
  [
    new V1.HandDealt(2, new Seat(2), FirstHands), new V1.BiddingWon(Dee, Bid.Two), new V1.TrumpSelected(Dee, Suit.Hearts),
    new V1.HandScored(Team.EastWest, -2, new GameScore(3, -2)),
  ];

  [Fact]
  public void Start_with_no_hands_in_the_history() =>
    Given(Bidding).History.Should().BeEmpty();

  [Fact]
  public void Record_a_scored_hand_with_its_dealer_bid_tricks_points_and_totals() =>
    Given(FirstHandOver).History.Should().Equal(FirstHand);

  [Fact]
  public void Keep_the_history_through_the_next_deal_and_add_each_hand_in_order()
  {
    var game = Given([.. FirstHandOver, .. SecondHandSet]);

    game.History.Should().Equal(FirstHand,
      new ScoredHand(2, new Seat(2), new PlacedBid(Dee, new Seat(3), Bid.Two), BidderTricks: 0, NorthSouthPoints: 0, EastWestPoints: -2,
        Totals: new GameScore(3, -2)));
    game.History[1].BiddingTeam.Should().Be(Team.EastWest);
  }

  [Fact]
  public void Record_a_lone_players_Hoss_as_the_bid()
  {
    var game = Given([.. AnnPlaysAloneSpades, new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0))]);

    game.History.Should().Equal(new ScoredHand(1, new Seat(1), new PlacedBid(Ann, new Seat(0), Bid.Hoss), BidderTricks: 0,
      NorthSouthPoints: -12, EastWestPoints: 0, Totals: new GameScore(-12, 0)));
  }

  [Fact]
  public void Keep_the_history_once_the_game_is_won() =>
    Given([.. FirstHandOver, new V1.GameWon(Team.NorthSouth)]).History.Should().Equal(FirstHand);

  [Fact]
  public void Build_the_same_history_through_Apply_as_through_Fold()
  {
    var applied = FirstHandOver.Skip(1).Aggregate(HossGame.Create((V1.GameCreated)FirstHandOver[0]), (game, e) => game.Apply((dynamic)e));

    ((HossGame)applied).History.Should().Equal(Given(FirstHandOver).History);
  }
}
