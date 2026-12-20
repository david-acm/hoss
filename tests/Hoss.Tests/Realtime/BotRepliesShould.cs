using Hoss.Domain;
using Hoss.Features.QuickReactions;
using Hoss.Realtime;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Realtime;

/// <summary>A bot now and then answers a person's quick reaction: rarely, from a bot at the table, always the same way.</summary>
public class BotRepliesShould
{
  private static readonly Seat Ann = new(0);

  /// <summary>Ann's table at many different versions (the version is part of the seed).</summary>
  private static IEnumerable<HossGame> Tables(object[] events) =>
    Enumerable.Range(1, 400).Select(version => { var game = Given(events); game.Version = version; return game; });

  [Fact]
  public void Never_answer_at_a_table_without_bots()
  {
    Tables(FullTable).Should().OnlyContain(game =>
      QuickReactions.All.All(reaction => BotReplies.For(game, Ann, reaction) == null));
  }

  [Fact]
  public void Answer_rarely_about_one_time_in_four()
  {
    var answered = Tables(AnnAndThreeBots).Count(game => BotReplies.For(game, Ann, QuickReactions.Nice) is not null);

    answered.Should().BeInRange(60, 140, "about a quarter of 400, never every time");
  }

  [Fact]
  public void Answer_from_a_bot_seat_never_the_sender()
  {
    var bots = Given(AnnAndThreeBots).Players.Where(p => p.Bot is not null).Select(p => p.Seat.Number).ToHashSet();

    Tables(AnnAndThreeBots).Select(game => BotReplies.For(game, Ann, QuickReactions.WellPlayed)).OfType<BotReply>()
      .Should().NotBeEmpty().And.OnlyContain(reply => bots.Contains(reply.Seat));
  }

  [Theory]
  [InlineData(QuickReactions.Nice, QuickReactions.Phew)]
  [InlineData(QuickReactions.SorryPartner, QuickReactions.Phew)]
  [InlineData(QuickReactions.Oops, QuickReactions.Phew)]
  [InlineData(QuickReactions.WellPlayed, QuickReactions.Nice)]
  [InlineData(QuickReactions.Party, QuickReactions.Party)]
  public void Answer_a_compliment_or_an_apology_in_kind(string said, string answer)
  {
    Tables(AnnAndThreeBots).Select(game => BotReplies.For(game, Ann, said)).OfType<BotReply>()
      .Should().NotBeEmpty().And.OnlyContain(reply => reply.Reaction == answer);
  }

  [Theory]
  [InlineData(QuickReactions.Eyes)]
  [InlineData(QuickReactions.Phew)]
  [InlineData(QuickReactions.YourTurn)]
  public void Not_answer_a_look_a_phew_or_a_nudge(string said) =>
    Tables(AnnAndThreeBots).Should().OnlyContain(game => BotReplies.For(game, Ann, said) == null);

  [Fact]
  public void Answer_the_same_way_every_time_for_the_same_moment()
  {
    var game = Tables(AnnAndThreeBots).First(g => BotReplies.For(g, Ann, QuickReactions.Nice) is not null);

    BotReplies.For(game, Ann, QuickReactions.Nice).Should().Be(BotReplies.For(game, Ann, QuickReactions.Nice));
  }

  [Fact]
  public void Not_answer_a_bot()
  {
    var game = Given(FourBots(BotLevel.Easy, BotLevel.Easy, BotLevel.Easy, BotLevel.Easy));

    QuickReactions.All.Should().OnlyContain(reaction => BotReplies.For(game, Ann, reaction) == null);
  }
}
