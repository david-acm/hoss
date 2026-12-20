using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.ReplaceWithBot;

public class ReplaceWithBotDeciderShould
{
  private static IReadOnlyList<object> Replace(HossGame state, PlayerId by, int seat, BotLevel level = BotLevel.Easy) =>
    Hoss.Features.ReplaceWithBot.ReplaceWithBotDecider.Decide(new Hoss.Features.ReplaceWithBot.ReplaceWithBot(by, seat, level), state);

  /// <summary>Ann (NS, 0) and Cid (NS, 2) and Dee (EW, 3) are people, Ada (EW, 1) a Medium bot; everyone is ready, Ada deals.</summary>
  private static readonly object[] MixedTable =
  [
    Created, Joined(1, "Ann", Team.NorthSouth, 0), Bot(2, "Ada", Team.EastWest, 1, BotLevel.Medium),
    Joined(3, "Cid", Team.NorthSouth, 2), Joined(4, "Dee", Team.EastWest, 3), Ready(1), Ready(3), Ready(4),
  ];

  [Theory]
  [InlineData(BotLevel.Easy)]
  [InlineData(BotLevel.Medium)]
  [InlineData(BotLevel.Hard)]
  public void Give_the_seat_of_a_player_who_left_to_a_bot_at_the_level_chosen(BotLevel level) =>
    Replace(Given([.. Bidding, Left(Dee, 3)]), Ann, 3, level).Should().Equal(new V1.BotTookSeat(new Seat(3), "Ada", level, Ann));

  [Fact]
  public void Name_the_bot_with_a_name_nobody_at_the_table_has() =>
    Replace(Given([.. MixedTable, Left(new PlayerId(4), 3)]), Ann, 3).Should()
      .Equal(new V1.BotTookSeat(new Seat(3), "Bix", BotLevel.Easy, Ann));

  [Fact]
  public void Not_give_the_bot_the_name_of_the_player_who_left() =>
    Replace(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0), Joined(2, "Ada", Team.EastWest, 1), Joined(3, "Cid", Team.NorthSouth, 2),
        Joined(4, "Dee", Team.EastWest, 3), Ready(1), Ready(2), Ready(3), Ready(4), Left(Bob, 1)), Ann, 1)
      .Should().Equal(new V1.BotTookSeat(new Seat(1), "Bix", BotLevel.Easy, Ann));

  [Fact]
  public void Let_any_person_still_at_the_table_give_the_seat_to_a_bot() =>
    Replace(Given([.. Bidding, Left(Dee, 3)]), Bob, 3).Should().Equal(new V1.BotTookSeat(new Seat(3), "Ada", BotLevel.Easy, Bob));

  [Fact]
  public void Reject_a_seat_whose_player_is_still_there() =>
    Replace(Given([.. Bidding, Left(Dee, 3)]), Ann, 1).Should().Equal(new SeatNotLeft(1));

  [Fact]
  public void Reject_a_seat_a_bot_already_took() =>
    Replace(Given([.. Bidding, Left(Dee, 3), StandIn(3, "Ada", Bob)]), Ann, 3).Should().Equal(new SeatNotLeft(3));

  [Fact]
  public void Reject_a_seat_that_is_not_at_the_table() =>
    Replace(Given([.. Bidding, Left(Dee, 3)]), Ann, 7).Should().Equal(new SeatNotLeft(7));

  [Fact]
  public void Give_the_first_seat_to_a_bot_too() =>
    Replace(Given([.. Bidding, Left(Ann, 0)]), Bob, 0).Should().Equal(new V1.BotTookSeat(new Seat(0), "Ada", BotLevel.Easy, Bob));

  [Theory]
  [InlineData(4)]
  [InlineData(-1)]
  public void Reject_a_seat_just_past_either_end_of_the_table(int seat) =>
    Replace(Given([.. Bidding, Left(Dee, 3)]), Ann, seat).Should().Equal(new SeatNotLeft(seat));

  [Fact]
  public void Reject_a_player_who_left_themselves() =>
    Replace(Given([.. Bidding, Left(Dee, 3), Left(Bob, 1)]), Bob, 3).Should().Equal(new PlayerLeftTheGame(Bob));

  [Fact]
  public void Reject_a_bot_giving_the_seat_away() =>
    Replace(Given([.. MixedTable, Left(new PlayerId(4), 3)]), new PlayerId(2), 3).Should().Equal(new NotAPerson(new PlayerId(2)));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    Replace(Given([.. Bidding, Left(Dee, 3)]), new PlayerId(99), 3).Should().Equal(new PlayerNotInGame(new PlayerId(99)));

  [Fact]
  public void Reject_an_unknown_level() =>
    Replace(Given([.. Bidding, Left(Dee, 3)]), Ann, 3, (BotLevel)7).Should().Equal(new UnknownBotLevel((BotLevel)7));

  [Fact]
  public void Reject_a_stand_in_once_the_game_is_won() =>
    Replace(Given(Won(Left(Dee, 3))), Ann, 3).Should().Equal(new GameNotInPlay(GameStage.Finished));
}
