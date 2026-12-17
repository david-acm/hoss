using Hoss.Features.GetFeatures;
using Hoss.Features.Usage;

namespace Hoss.Tests.Features.Usage;

/// <summary>What <c>POST /api/usage</c> accepts: a name from the fixed list, a visit, and a real flag only where one belongs.</summary>
public class UsageRulesShould
{
  private static readonly Guid Visit = new("0b7e5c1d-0000-4000-8000-0000000000aa");

  [Theory]
  [InlineData(UsageEvent.LearnStarted)]
  [InlineData(UsageEvent.LearnSkipped)]
  [InlineData(UsageEvent.LearnFinished)]
  [InlineData(UsageEvent.CoachScoring)]
  [InlineData(UsageEvent.JoinByCode)]
  [InlineData(UsageEvent.InviteOpened)]
  [InlineData(UsageEvent.AppVisit)]
  [InlineData(UsageEvent.LastWayBots)]
  [InlineData(UsageEvent.LastWayFriends)]
  [InlineData(UsageEvent.LastWayJoined)]
  public void Accept_an_event_from_the_list(UsageEvent name) =>
    UsageRules.Accepts(new SendUsage(Visit, name)).Should().BeTrue();

  [Fact]
  public void Refuse_a_name_that_is_not_on_the_list() =>
    UsageRules.Accepts(new SendUsage(Visit, (UsageEvent)999)).Should().BeFalse();

  [Fact]
  public void Refuse_an_event_without_a_visit() =>
    UsageRules.Accepts(new SendUsage(Guid.Empty, UsageEvent.LearnStarted)).Should().BeFalse();

  [Theory]
  [InlineData(UsageEvent.FlagOn)]
  [InlineData(UsageEvent.FlagOff)]
  public void Accept_a_flag_seen_by_its_name(UsageEvent name) =>
    UsageRules.Accepts(new SendUsage(Visit, name, HossFeatures.LearnMode)).Should().BeTrue();

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("my name is Ann")]
  [InlineData("learnmode")]
  public void Refuse_a_flag_that_is_not_a_feature_flag(string? flag) =>
    UsageRules.Accepts(new SendUsage(Visit, UsageEvent.FlagOn, flag)).Should().BeFalse();

  [Fact]
  public void Refuse_a_flag_on_an_event_that_has_none() =>
    UsageRules.Accepts(new SendUsage(Visit, UsageEvent.LearnStarted, HossFeatures.LearnMode)).Should().BeFalse();
}
