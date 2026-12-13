using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.ReturnToSeat;

public class ReturnToSeatDeciderShould
{
  private static IReadOnlyList<object> Return(HossGame state, PlayerId player) =>
    Hoss.Features.ReturnToSeat.ReturnToSeatDecider.Decide(new Hoss.Features.ReturnToSeat.ReturnToSeat(player), state);

  [Fact]
  public void Bring_a_player_back_to_the_seat_that_waited_for_them() =>
    Return(Given([.. Bidding, Left(Dee, 3)]), Dee).Should().Equal(new V1.PlayerReturned(Dee, new Seat(3)));

  [Fact]
  public void Bring_a_player_back_to_the_seat_a_bot_took() =>
    Return(Given([.. Bidding, Left(Dee, 3), StandIn(3, "Ada", Ann)]), Dee).Should().Equal(new V1.PlayerReturned(Dee, new Seat(3)));

  [Fact]
  public void Reject_a_player_who_did_not_leave() =>
    Return(Given([.. Bidding, Left(Dee, 3)]), Ann).Should().Equal(new PlayerNotLeft(Ann));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    Return(Given(Bidding), new PlayerId(99)).Should().Equal(new PlayerNotInGame(new PlayerId(99)));

  [Fact]
  public void Reject_coming_back_once_the_game_is_won() =>
    Return(Given(Won(Left(Dee, 3))), Dee).Should().Equal(new GameNotInPlay(GameStage.Finished));
}
