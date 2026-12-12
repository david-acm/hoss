using Hoss.Domain;
using Hoss.Features.Bots;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.Bots;

public class BotTurnShould
{
  private static readonly BotSettings Settings = new() { MoveDelay = TimeSpan.FromMilliseconds(800), DealDelay = TimeSpan.FromSeconds(4) };

  [Fact]
  public void Be_due_for_the_bot_whose_move_it_is_at_the_game_version() =>
    BotTurn.Due(Given(AnnAndThreeBots) with { Version = 6 }).Should().Be(new BotTurn(Code.Value, new Seat(1), 6));

  [Fact]
  public void Not_be_due_when_a_human_is_to_move() =>
    BotTurn.Due(Given(Bidding)).Should().BeNull();

  [Fact]
  public void Not_be_due_in_the_lobby() =>
    BotTurn.Due(Given(AnnAndThreeBots.SkipLast(1).ToArray())).Should().BeNull();

  [Fact]
  public void Not_be_due_once_the_game_is_won() =>
    BotTurn.Due(Given([.. AnnAndThreeBots, new V1.HandScored(Team.NorthSouth, 31, new GameScore(31, 0)), new V1.GameWon(Team.NorthSouth)]))
      .Should().BeNull();

  [Fact]
  public void Wait_the_move_delay_before_the_first_deal() =>
    BotTurn.DelayFor(Given(AnnAndThreeBots), Settings).Should().Be(Settings.MoveDelay);

  [Fact]
  public void Wait_the_deal_delay_before_dealing_after_a_scored_hand() =>
    BotTurn.DelayFor(Given([.. AnnPlaysAloneSpades, new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0))]), Settings)
      .Should().Be(Settings.DealDelay);

  [Fact]
  public void Wait_the_move_delay_before_any_other_move() =>
    BotTurn.DelayFor(Given(Bidding), Settings).Should().Be(Settings.MoveDelay);

  [Fact]
  public void Roll_the_same_dice_for_the_same_turn() =>
    new BotTurn(123_456, new Seat(2), 9).Dice().Next().Should().Be(new BotTurn(123_456, new Seat(2), 9).Dice().Next());

  [Fact]
  public void Roll_other_dice_for_a_later_turn() =>
    Enumerable.Range(0, 5).Select(_ => new BotTurn(123_456, new Seat(2), 9).Dice().Next())
      .Should().NotEqual(Enumerable.Range(0, 5).Select(_ => new BotTurn(123_456, new Seat(2), 10).Dice().Next()));
}
