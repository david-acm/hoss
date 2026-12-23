using Hoss.Domain;
using Hoss.Features.QuickReactions;

namespace Hoss.Tests.Realtime;

/// <summary>The fixed set of quick reactions the hub accepts.</summary>
public class QuickReactionsShould
{
  [Fact]
  public void Be_the_eight_the_owner_chose_then_the_four_classic_ones_in_the_fans_order() =>
    QuickReactions.All.Should().Equal(
      "nice", "sorry-partner", "well-played", "oops", "eyes", "phew", "party", "your-turn",
      "jiminy-christmas", "good-night-nurse", "for-petes-sake", "bless-your-heart");

  [Fact]
  public void Keep_the_first_eight_where_they_were_so_the_bots_answers_stay_the_same() =>
    QuickReactions.All.Take(8).Should().Equal(QuickReactions.Nice, QuickReactions.SorryPartner, QuickReactions.WellPlayed,
      QuickReactions.Oops, QuickReactions.Eyes, QuickReactions.Phew, QuickReactions.Party, QuickReactions.YourTurn);

  [Theory]
  [InlineData("jiminy-christmas")]
  [InlineData("good-night-nurse")]
  [InlineData("for-petes-sake")]
  [InlineData("bless-your-heart")]
  public void Know_the_classic_table_reactions(string reaction) => QuickReactions.IsKnown(reaction).Should().BeTrue();

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("Nice")]
  [InlineData("you stink")]
  public void Know_nothing_else(string? reaction) => QuickReactions.IsKnown(reaction).Should().BeFalse();

  [Fact]
  public void Wait_three_seconds_between_two_reactions_of_a_seat() => QuickReactions.Gap.Should().Be(TimeSpan.FromSeconds(3));

  [Fact]
  public void Share_the_bots_names_with_the_server() => Hoss.Domain.BotNames.All.Should().Equal(BotRoster.Names);
}
