using Hoss.Tables;

namespace Hoss.Tests.Tables;

/// <summary>The two table limits as the owner may write them (docs/table-limits.md): unset is no limit, bots wait first, never a throw.</summary>
public class TableLimitsShould
{
  [Theory]
  [InlineData(null, null)]
  [InlineData("", " ")]
  [InlineData("0", "0")]
  public void Be_no_limit_when_unset_or_zero(string? bots, string? friends) =>
    TableLimits.From(bots, friends).Should().Be(TableLimits.None);

  [Fact]
  public void Read_a_lower_limit_for_bots_and_a_higher_one_for_friends()
  {
    var limits = TableLimits.From("28", " 35 ");

    limits.Should().Be(new TableLimits(28, 35));
    limits.For(TableKind.Bots).Should().Be(28);
    limits.For(TableKind.Friends).Should().Be(35);
  }

  [Fact]
  public void Limit_bots_alone_when_only_their_limit_is_set() =>
    TableLimits.From("28", null).Should().Be(new TableLimits(28, 0));

  [Fact]
  public void Never_turn_friends_away_while_bot_tables_still_start_when_only_the_friends_limit_is_set() =>
    TableLimits.From(null, "35").Should().Be(new TableLimits(35, 35));

  [Fact]
  public void Bring_a_bot_limit_above_the_friends_limit_down_to_it_and_say_so()
  {
    var limits = TableLimits.From("50", "35");

    (limits.Bots, limits.Friends).Should().Be((35, 35));
    limits.Problem.Should().Contain(TableLimits.BotsKey).And.Contain(TableLimits.FriendsKey);
  }

  [Theory]
  [InlineData("-1")]
  [InlineData("ten")]
  [InlineData("3.5")]
  [InlineData("99999999999")]
  public void Read_a_value_that_is_no_count_as_no_limit_and_say_so(string written)
  {
    var limits = TableLimits.From(written, null);

    limits.Bots.Should().Be(0);
    limits.Problem.Should().Contain(TableLimits.BotsKey);
    TableLimits.From(null, written).Problem.Should().Contain(TableLimits.FriendsKey);
  }
}
