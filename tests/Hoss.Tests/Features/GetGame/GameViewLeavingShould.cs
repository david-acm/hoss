using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

public class GameViewLeavingShould
{
  [Fact]
  public void Show_a_seat_that_waits_under_its_player_s_name_marked_left() =>
    GameView.For(Given([.. Bidding, Left(Dee, 3)]), viewer: null).Players.Select(p => (p.Name, p.Left, p.Bot))
      .Should().Equal(("Ann", false, null), ("Bob", false, null), ("Cid", false, null), ("Dee", true, null));

  [Fact]
  public void Show_a_stand_in_bot_under_its_own_name_and_level() =>
    GameView.For(Given([.. Bidding, Left(Dee, 3), StandIn(3, "Ada", Ann, BotLevel.Medium)]), viewer: null).Players
      .Single(p => p.Seat == 3).Should().Match<PlayerView>(p => p.PlayerId == 4 && p.Name == "Ada" && p.Bot == BotLevel.Medium && p.Left && p.Cards == 6);

  [Fact]
  public void Show_the_player_who_left_none_of_the_seat_s_cards() =>
    GameView.For(Given([.. Bidding, Left(Dee, 3), StandIn(3, "Ada", Ann)]), viewer: Dee).Hand.Should().BeEmpty();

  [Fact]
  public void Show_the_returning_player_their_cards_again() =>
    GameView.For(Given([.. Bidding, Left(Dee, 3), Returned(Dee, 3)]), viewer: Dee).Hand.Should().Equal(FirstHands[new Seat(3)]);
}
