using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.LeaveGame;

public class LeaveGameDeciderShould
{
  private static IReadOnlyList<object> Leave(HossGame state, PlayerId player) =>
    Hoss.Features.LeaveGame.LeaveGameDecider.Decide(new Hoss.Features.LeaveGame.LeaveGame(player), state);

  [Fact]
  public void Let_a_seated_person_leave_a_game_in_play() =>
    Leave(Given(Bidding), Dee).Should().Equal(new V1.PlayerLeft(Dee, new Seat(3)));

  [Fact]
  public void Let_the_dealer_leave_before_the_deal() =>
    Leave(Given(ReadyToDeal), Bob).Should().Equal(new V1.PlayerLeft(Bob, new Seat(1)));

  [Fact]
  public void Let_a_player_leave_in_the_middle_of_a_trick() =>
    Leave(Given([.. PlayingSpades, Played(Cid, "JS")]), Ann).Should().Equal(new V1.PlayerLeft(Ann, new Seat(0)));

  [Fact]
  public void Let_the_partner_who_sits_out_leave_during_the_exchange() =>
    Leave(Given(AnnHosses(Suit.Spades)), Cid).Should().Equal(new V1.PlayerLeft(Cid, new Seat(2)));

  [Fact]
  public void Reject_leaving_in_the_lobby() =>
    Leave(Given(FullTable), Ann).Should().Equal(new GameNotInPlay(GameStage.Lobby));

  [Fact]
  public void Reject_leaving_a_game_that_is_won() =>
    Leave(Given(Won()), Bob).Should().Equal(new GameNotInPlay(GameStage.Finished));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    Leave(Given(Bidding), new PlayerId(99)).Should().Equal(new PlayerNotInGame(new PlayerId(99)));

  [Fact]
  public void Reject_leaving_twice() =>
    Leave(Given([.. Bidding, Left(Dee, 3)]), Dee).Should().Equal(new PlayerLeftTheGame(Dee));

  [Fact]
  public void Reject_leaving_again_once_a_bot_plays_the_seat() =>
    Leave(Given([.. Bidding, Left(Dee, 3), StandIn(3, "Ada", Ann)]), Dee).Should().Equal(new PlayerLeftTheGame(Dee));

  [Fact]
  public void Reject_a_bot_leaving() =>
    Leave(Given(AnnAndThreeBots), new PlayerId(2)).Should().Equal(new NotAPerson(new PlayerId(2)));
}
