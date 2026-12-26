using Hoss.Domain;
using Hoss.Features.Bots;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.Bots;

public class BotTurnShould
{
  private static readonly BotSettings Settings = new()
  {
    MoveDelayMin = TimeSpan.FromMilliseconds(1100), MoveDelayMax = TimeSpan.FromMilliseconds(1500), DealDelay = TimeSpan.FromSeconds(4),
    FirstBidDelay = TimeSpan.FromMilliseconds(2600), RevealDelay = TimeSpan.FromMilliseconds(1500),
  };

  private static BotPace Pace() => new(new Random(42));

  [Fact]
  public void Be_due_for_the_bot_whose_move_it_is_at_the_game_version() =>
    BotTurn.Due(Given(AnnAndThreeBots) with { Version = 6 }).Should().Be(new BotTurn(Code.Value, new Seat(1), 6));

  [Fact]
  public void Not_be_due_when_a_human_is_to_move() =>
    BotTurn.Due(Given(Bidding)).Should().BeNull();

  /// <summary>Ann (a person, seat 0) and Bix (a bot, seat 2) are asked about seat 3's Hoss, with the bot in seat 1: Bix does not wait for Ann, nor Ann's answer stop her.</summary>
  [Fact]
  public void Be_due_for_a_bot_asked_about_a_Hoss_beside_a_person()
  {
    var bots = AnnAndThreeBots.OfType<V1.BotSeated>().ToDictionary(b => b.Seat.Number, b => b.PlayerId);
    var asked = Given([.. AnnAndThreeBots, Dealt, Placed(bots[2], Bid.Pass), Placed(bots[3], Bid.Hoss)]);
    var annAnswered = Given([.. AnnAndThreeBots, Dealt, Placed(bots[2], Bid.Pass), Placed(bots[3], Bid.Hoss), Placed(Ann, Bid.DoubleHoss)]);

    asked.ToMove.Should().Equal(new Seat(0), new Seat(1), new Seat(2));
    BotTurn.Due(asked)!.Seat.Should().Be(new Seat(1));
    BotTurn.Due(annAnswered)!.Seat.Should().Be(new Seat(1));
    BotTurn.Due(HossGame.Fold(annAnswered, [Placed(bots[1], Bid.Pass)]))!.Seat.Should().Be(new Seat(2));
  }

  [Fact]
  public void Run_out_of_time_for_the_people_asked_about_a_Hoss()
  {
    var asked = After(Placed(Cid, Bid.Hoss)) with { Version = 12 };
    var bobLeft = After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass));

    BotTurn.TimeUp(asked).Should().Be(new BotTurn(Code.Value, new Seat(3), 12));
    BotTurn.TimeUp(bobLeft)!.Seat.Should().Be(new Seat(1));
  }

  [Fact]
  public void Have_no_time_to_run_out_when_no_Hoss_waits_for_a_person()
  {
    BotTurn.TimeUp(After(Placed(Cid, Bid.Five))).Should().BeNull("an ordinary bid has no time limit");
    BotTurn.TimeUp(Given(SelectingTrump)).Should().BeNull();
    BotTurn.TimeUp(Given(AnnAndThreeBots)).Should().BeNull();
  }

  [Fact]
  public void Let_a_bot_answer_a_Hoss_before_the_persons_time_can_run_out()
  {
    var bots = AnnAndThreeBots.OfType<V1.BotSeated>().ToDictionary(b => b.Seat.Number, b => b.PlayerId);
    object[] called = [.. AnnAndThreeBots, Dealt, Placed(bots[2], Bid.Pass), Placed(bots[3], Bid.Hoss), Placed(bots[1], Bid.Pass)];

    BotTurn.TimeUp(Given(called)).Should().BeNull("Bix (a bot) is still to answer, and does by itself");
    BotTurn.TimeUp(Given([.. called, Placed(bots[2], Bid.Pass)]))!.Seat.Should().Be(new Seat(0));
  }

  [Fact]
  public void Not_be_due_in_the_lobby() =>
    BotTurn.Due(Given(AnnAndThreeBots.SkipLast(1).ToArray())).Should().BeNull();

  [Fact]
  public void Not_be_due_once_the_game_is_won() =>
    BotTurn.Due(Given([.. AnnAndThreeBots, new V1.HandScored(Team.NorthSouth, 31, new GameScore(31, 0)), new V1.GameWon(Team.NorthSouth)]))
      .Should().BeNull();

  [Fact]
  public void Wait_within_the_move_delay_before_the_first_deal() =>
    BotTurn.DelayFor(Given(AnnAndThreeBots), Settings, Pace()).Should()
      .BeGreaterThanOrEqualTo(Settings.MoveDelayMin).And.BeLessThanOrEqualTo(Settings.MoveDelayMax);

  [Fact]
  public void Wait_the_deal_delay_before_dealing_after_a_scored_hand() =>
    BotTurn.DelayFor(Given([.. AnnPlaysAloneSpades, new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0))]), Settings, Pace())
      .Should().Be(TimeSpan.FromSeconds(4));

  [Fact]
  public void Wait_within_the_move_delay_before_any_other_move() =>
    Enumerable.Range(0, 200).Select(_ => BotTurn.DelayFor(After(Placed(Cid, Bid.Pass)), Settings, Pace()))
      .Should().AllSatisfy(delay => delay.Should().BeGreaterThanOrEqualTo(Settings.MoveDelayMin).And.BeLessThanOrEqualTo(Settings.MoveDelayMax));

  /// <summary>Three bots asked about a Hoss answer in turn, yet all inside the time people have, however short it is set.</summary>
  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  [InlineData(30)]
  public void Answer_a_Hoss_inside_the_time_people_have(int seconds)
  {
    var hoss = Placed(Cid, Bid.Hoss) with { AnswerSeconds = seconds };
    var pace = Pace();
    var first = Enumerable.Range(0, 200).Select(_ => BotTurn.DelayFor(After(hoss), Settings, pace)).Max();
    var next = Enumerable.Range(0, 200).Select(_ => BotTurn.DelayFor(After(hoss, Placed(Dee, Bid.Pass)), Settings, pace)).Max();

    (first + next + next).Should().BeLessThan(TimeSpan.FromSeconds(seconds));
  }

  /// <summary>More time for people, or none set, does not slow the bots down.</summary>
  [Theory]
  [InlineData(0)]
  [InlineData(3)]
  [InlineData(30)]
  public void Think_about_a_Hoss_as_about_any_move_when_there_is_time(int seconds) =>
    BotTurn.DelayFor(After(Placed(Cid, Bid.Hoss) with { AnswerSeconds = seconds }), Settings, Pace()).Should()
      .BeGreaterThanOrEqualTo(Settings.MoveDelayMin).And.BeLessThanOrEqualTo(Settings.MoveDelayMax);

  [Fact]
  public void Wait_for_the_deal_to_land_and_cool_off_before_the_first_bid_of_a_hand() =>
    Enumerable.Range(0, 200).Select(_ => BotTurn.DelayFor(Given(Bidding), Settings, Pace()))
      .Should().AllSatisfy(delay => delay.Should()
        .BeGreaterThanOrEqualTo(Settings.FirstBidDelay + Settings.MoveDelayMin).And.BeLessThanOrEqualTo(Settings.FirstBidDelay + Settings.MoveDelayMax));

  [Fact]
  public void Wait_for_the_pairing_reveal_too_before_the_first_bid_of_a_game_a_bot_dealt()
  {
    // Ada (a bot, seat 1) dealt the first hand: the table opened on the pairing reveal, which holds the deal back.
    var game = Given([.. AnnAndThreeBots, Dealt]);

    BotTurn.DelayFor(game, Settings, Pace()).Should()
      .BeGreaterThanOrEqualTo(Settings.RevealDelay + Settings.FirstBidDelay + Settings.MoveDelayMin)
      .And.BeLessThanOrEqualTo(Settings.RevealDelay + Settings.FirstBidDelay + Settings.MoveDelayMax);
  }

  [Fact]
  public void Not_wait_for_the_pairing_reveal_after_the_first_hand() =>
    BotTurn.DelayFor(Given([.. AnnAndThreeBots, Dealt]) with { HandNumber = 2 }, Settings, Pace()).Should()
      .BeLessThanOrEqualTo(Settings.FirstBidDelay + Settings.MoveDelayMax);

  [Fact]
  public void Wait_a_fixed_move_delay_when_the_old_setting_is_used() =>
    BotTurn.DelayFor(After(Placed(Cid, Bid.Pass)), new BotSettings { MoveDelay = TimeSpan.Zero }, Pace()).Should().Be(TimeSpan.Zero);

  [Fact]
  public void Roll_the_same_dice_for_the_same_turn() =>
    new BotTurn(123_456, new Seat(2), 9).Dice().Next().Should().Be(new BotTurn(123_456, new Seat(2), 9).Dice().Next());

  [Fact]
  public void Roll_other_dice_for_a_later_turn() =>
    Enumerable.Range(0, 5).Select(_ => new BotTurn(123_456, new Seat(2), 9).Dice().Next())
      .Should().NotEqual(Enumerable.Range(0, 5).Select(_ => new BotTurn(123_456, new Seat(2), 10).Dice().Next()));
}
