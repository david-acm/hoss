using Hoss.Domain;
using Hoss.Features.QuickReactions;

namespace Hoss.Tests.Realtime;

/// <summary>The fixed set of quick reactions the hub accepts.</summary>
public class QuickReactionsShould
{
  [Fact]
  public void Be_the_eight_the_owner_chose_in_the_fans_order() =>
    QuickReactions.All.Should().Equal("nice", "sorry-partner", "well-played", "oops", "eyes", "phew", "party", "your-turn");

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
