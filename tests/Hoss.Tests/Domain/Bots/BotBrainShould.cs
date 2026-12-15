using Hoss.Domain;
using Hoss.Domain.Bots;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Domain.Bots;

public class BotBrainShould
{
  private static readonly BotView Leading = BotView.For(Given(PlayingSpades), new Seat(2))!;

  [Fact]
  public void Decide_an_Easy_move_with_the_Easy_strategy() =>
    BotBrain.Decide(Leading, BotLevel.Easy, new Random(5)).Should().Be(EasyBot.Decide(Leading, new Random(5)));

  [Fact]
  public void Decide_a_legal_Medium_move() =>
    BotBrain.Decide(Leading, BotLevel.Medium, new Random(5)).Should().BeOfType<BotMove.Play>()
      .Which.Card.Should().BeOneOf(Leading.LegalPlays);

  [Fact]
  public void Decide_a_Hard_move_with_the_Hard_strategy() =>
    BotBrain.Decide(Leading, BotLevel.Hard, new Random(5)).Should().Be(HardBot.Decide(Leading, new Random(5)));

  [Fact]
  public void Refuse_an_unknown_level() =>
    FluentActions.Invoking(() => BotBrain.Decide(Leading, (BotLevel)9, new Random(5))).Should().Throw<ArgumentOutOfRangeException>();
}
