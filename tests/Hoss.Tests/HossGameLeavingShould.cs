using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

public class HossGameLeavingShould
{
  [Fact]
  public void Mark_the_seat_of_a_player_who_left_and_keep_everything_else()
  {
    var before = Given(Bidding);
    var game = Given([.. Bidding, Left(Cid, 2)]);

    game.Player(Cid).Should().Be(before.Player(Cid)! with { Left = true });
    game.Hands.Should().BeEquivalentTo(before.Hands);
    game.CurrentSeat.Should().Be(new Seat(2));
    game.Stage.Should().Be(GameStage.Bidding);
  }

  [Fact]
  public void Let_a_stand_in_bot_play_the_seat_under_its_name_with_the_seat_s_id_and_cards()
  {
    var game = Given([.. Bidding, Left(Cid, 2), StandIn(2, "Ada", Ann, BotLevel.Medium)]);

    var seat = game.Player(Cid)!;
    (seat.Id, seat.Seat, seat.Name, seat.Left, seat.Bot, seat.StandIn).Should().Be((Cid, new Seat(2), "Cid", true, BotLevel.Medium, "Ada"));
    game.Hands[new Seat(2)].Should().Equal(FirstHands[new Seat(2)]);
  }

  [Fact]
  public void Give_the_seat_back_to_the_player_who_returns()
  {
    var game = Given([.. Bidding, Left(Cid, 2), StandIn(2, "Ada", Ann), Returned(Cid, 2)]);

    game.Player(Cid).Should().Be(Given(Bidding).Player(Cid));
  }

  [Fact]
  public void Give_the_returning_player_the_seat_s_cards_as_the_bot_left_them()
  {
    var game = Given([.. Bidding, Left(Cid, 2), StandIn(2, "Ada", Ann), Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass),
      Placed(Ann, Bid.Pass), Placed(Bob, Bid.One), new V1.BiddingWon(Bob, Bid.One), new V1.TrumpSelected(Bob, Suit.Hearts),
      Played(Cid, "9C"), Returned(Cid, 2)]);

    game.Hands[new Seat(2)].Should().Equal(Cards("KC JD 9H KH JS"));
    game.Player(Cid)!.Bot.Should().BeNull();
  }

  [Fact]
  public void Keep_play_where_it_was_when_a_player_returns()
  {
    var game = Given([.. PlayingSpades, Played(Cid, "JS"), Left(Dee, 3), Returned(Dee, 3)]);

    (game.Stage, game.CurrentSeat, game.TrickPlays.Count).Should().Be((GameStage.Playing, new Seat(3), 1));
  }
}
