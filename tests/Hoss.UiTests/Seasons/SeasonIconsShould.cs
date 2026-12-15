using Hoss.Features.GetFeatures;
using Hoss.Ui.Theme;

namespace Hoss.UiTests.Seasons;

/// <summary>
/// The app icon follows the season like the rest of the Christmas layer: the Christmas icon from December 1 to January 6
/// with the Christmas flag on, the standard one otherwise. The iOS app asks it whether to switch its icon, and switches
/// only when the icon it shows is not the one wanted (iOS tells the player each time an app changes its icon).
/// </summary>
public sealed class SeasonIconsShould
{
  private static SeasonIcons On(int month, int day, bool christmasFlag = true)
  {
    var flags = new FeatureFlags();
    flags.Set(new Dictionary<string, bool> { [HossFeatures.Christmas] = christmasFlag });
    return new SeasonIcons(new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero))), flags);
  }

  [Fact]
  public void ShowTheChristmasIconInSeasonWithTheFlagOn() =>
    On(12, 15).Now.Should().Be(IconSet.Christmas);

  [Fact]
  public void ShowTheStandardIconWithTheFlagOff() =>
    On(12, 15, christmasFlag: false).Now.Should().Be(IconSet.Standard);

  [Fact]
  public void ShowTheStandardIconInJuly() =>
    On(7, 14).Now.Should().Be(IconSet.Standard);

  [Fact]
  public void FollowTheFlagWhenItChanges()
  {
    var flags = new FeatureFlags();
    var icons = new SeasonIcons(new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero))), flags);

    flags.Set(new Dictionary<string, bool> { [HossFeatures.Christmas] = false });

    icons.Now.Should().Be(IconSet.Standard);
  }

  [Fact]
  public void LinkTheStandardIconsOnTheWeb()
  {
    IconSet.Standard.Favicon.Should().Be("icons/favicon.svg");
    IconSet.Standard.Png32.Should().Be("icons/favicon-32.png");
    IconSet.Standard.AppleTouch.Should().Be("icons/apple-touch-icon.png");
  }

  [Fact]
  public void LinkTheChristmasIconsFromTheirOwnFolder()
  {
    IconSet.Christmas.Favicon.Should().Be("icons/christmas/favicon.svg");
    IconSet.Christmas.Png32.Should().Be("icons/christmas/favicon-32.png");
    IconSet.Christmas.AppleTouch.Should().Be("icons/christmas/apple-touch-icon.png");
  }

  [Fact]
  public void UseThePrimaryIosIconOutOfSeasonAndTheAlternateOneInSeason()
  {
    IconSet.Standard.IosName.Should().BeNull("null is iOS's name for the app's primary icon");
    IconSet.Christmas.IosName.Should().Be("AppIconChristmas");
  }

  [Theory]
  [InlineData(Season.None, null)]
  [InlineData(Season.Christmas, "AppIconChristmas")]
  public void PickTheSetForASeason(Season season, string? iosName) =>
    IconSet.For(season).IosName.Should().Be(iosName);

  [Fact]
  public void SwitchToTheChristmasIconWhenThePrimaryOneShowsInSeason()
  {
    On(12, 15).NeedsSwitch(current: null, out var target).Should().BeTrue();

    target.Should().Be("AppIconChristmas");
  }

  [Fact]
  public void SwitchBackToThePrimaryIconAfterTheSeason()
  {
    On(1, 7).NeedsSwitch(current: "AppIconChristmas", out var target).Should().BeTrue();

    target.Should().BeNull();
  }

  [Fact]
  public void SwitchBackWhenTheFlagIsTurnedOff() =>
    On(12, 15, christmasFlag: false).NeedsSwitch(current: "AppIconChristmas", out _).Should().BeTrue();

  [Theory]
  [InlineData(12, 15, "AppIconChristmas")]
  [InlineData(7, 14, null)]
  public void LeaveTheIconAloneWhenItIsAlreadyTheOneWanted(int month, int day, string? current) =>
    On(month, day).NeedsSwitch(current, out _).Should().BeFalse("iOS shows the player a notice on every switch");
}
