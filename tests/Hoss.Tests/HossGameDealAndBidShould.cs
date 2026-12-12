using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

public class HossGameDealAndBidShould
{
  [Fact]
  public void Start_in_the_lobby_with_no_hand_and_zero_scores()
  {
    var game = Given(FullTable);

    game.Stage.Should().Be(GameStage.Lobby);
    game.HandNumber.Should().Be(0);
    game.Dealer.Should().BeNull();
    game.CurrentSeat.Should().BeNull();
    game.Hands.Should().BeEmpty();
    game.Bids.Should().BeEmpty();
    game.WinningBid.Should().BeNull();
    game.Scores.Should().Be(new GameScore(0, 0));
  }

  [Fact]
  public void Stay_in_the_lobby_until_all_four_are_ready() =>
    Given([.. FullTable, Ready(1), Ready(2), Ready(3)]).Stage.Should().Be(GameStage.Lobby);

  [Fact]
  public void Stay_in_the_lobby_when_everyone_seated_so_far_is_ready() =>
    Given(Created, Joined(1, "Ann", Team.NorthSouth, 0), Ready(1)).Stage.Should().Be(GameStage.Lobby);

  [Fact]
  public void Be_ready_to_deal_with_seat_1_dealing_once_all_four_are_ready()
  {
    var game = Given(ReadyToDeal);

    game.Stage.Should().Be(GameStage.ReadyToDeal);
    game.Dealer.Should().Be(new Seat(1));
    game.CurrentSeat.Should().Be(new Seat(1));
    game.HandNumber.Should().Be(0);
  }

  [Fact]
  public void Open_bidding_left_of_the_dealer_once_a_hand_is_dealt()
  {
    var game = Given(Bidding);

    game.Stage.Should().Be(GameStage.Bidding);
    game.HandNumber.Should().Be(1);
    game.Dealer.Should().Be(new Seat(1));
    game.CurrentSeat.Should().Be(new Seat(2));
    game.Hands.Should().BeEquivalentTo(FirstHands, o => o.WithStrictOrdering());
    game.Bids.Should().BeEmpty();
  }

  [Fact]
  public void Record_each_bid_and_move_the_turn_clockwise()
  {
    var game = After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Pass));

    game.Bids.Should().Equal(
      new PlacedBid(Cid, new Seat(2), Bid.Two),
      new PlacedBid(Dee, new Seat(3), Bid.Pass));
    game.CurrentSeat.Should().Be(new Seat(0));
    game.Stage.Should().Be(GameStage.Bidding);
  }

  [Fact]
  public void Wrap_the_turn_from_seat_3_to_seat_0() =>
    After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass)).CurrentSeat.Should().Be(new Seat(0));

  [Fact]
  public void Give_the_bid_winner_the_turn_to_select_trump()
  {
    var game = After(
      Placed(Cid, Bid.Pass), Placed(Dee, Bid.Three), Placed(Ann, Bid.Pass), Placed(Bob, Bid.Pass),
      new V1.BiddingWon(Dee, Bid.Three));

    game.Stage.Should().Be(GameStage.SelectingTrump);
    game.CurrentSeat.Should().Be(new Seat(3));
    game.WinningBid.Should().Be(new PlacedBid(Dee, new Seat(3), Bid.Three));
  }

  [Fact]
  public void Pass_the_deal_one_seat_clockwise_and_clear_the_hand_for_the_next_hand()
  {
    var ended = After(
      Placed(Cid, Bid.Pass), Placed(Dee, Bid.Three), Placed(Ann, Bid.Pass), Placed(Bob, Bid.Pass),
      new V1.BiddingWon(Dee, Bid.Three)) with { Scores = new GameScore(0, 3) };

    var next = ended.NextHand();

    next.Stage.Should().Be(GameStage.ReadyToDeal);
    next.Dealer.Should().Be(new Seat(2));
    next.CurrentSeat.Should().Be(new Seat(2));
    next.HandNumber.Should().Be(1);
    next.Hands.Should().BeEmpty();
    next.Bids.Should().BeEmpty();
    next.WinningBid.Should().BeNull();
    next.Scores.Should().Be(new GameScore(0, 3));
  }

  [Fact]
  public void Deal_the_second_hand_from_the_next_dealer()
  {
    var secondHand = new V1.HandDealt(2, new Seat(2), FirstHands);

    var game = HossGame.Fold(Given(Bidding).NextHand(), [secondHand]);

    game.HandNumber.Should().Be(2);
    game.Dealer.Should().Be(new Seat(2));
    game.CurrentSeat.Should().Be(new Seat(3));
  }

  [Theory]
  [InlineData(0, 1)]
  [InlineData(1, 2)]
  [InlineData(2, 3)]
  [InlineData(3, 0)]
  public void Pass_to_the_next_seat_clockwise(int seat, int next) =>
    new Seat(seat).Next().Should().Be(new Seat(next));

  [Fact]
  public void Find_the_player_in_a_seat() =>
    Given(FullTable).PlayerAt(new Seat(3)).Name.Should().Be("Dee");
}
