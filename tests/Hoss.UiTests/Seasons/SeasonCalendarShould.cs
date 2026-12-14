using Hoss.Ui.Theme;

namespace Hoss.UiTests.Seasons;

/// <summary>Christmas from December 1 to January 6 by the device's date, nothing the rest of the year, unless forced.</summary>
public sealed class SeasonCalendarShould
{
  [Theory]
  [InlineData(2026, 12, 1)]
  [InlineData(2026, 12, 25)]
  [InlineData(2026, 12, 31)]
  [InlineData(2027, 1, 1)]
  [InlineData(2027, 1, 6)]
  public void CallItChristmasFromTheFirstOfDecemberToTwelfthNight(int year, int month, int day) =>
    SeasonCalendar.For(new DateOnly(year, month, day)).Should().Be(Season.Christmas);

  [Theory]
  [InlineData(2026, 11, 30)]
  [InlineData(2027, 1, 7)]
  [InlineData(2026, 7, 4)]
  [InlineData(2026, 3, 15)]
  public void CallItNoSeasonTheRestOfTheYear(int year, int month, int day) =>
    SeasonCalendar.For(new DateOnly(year, month, day)).Should().Be(Season.None);

  [Fact]
  public void ReadTheDateFromTheClock()
  {
    new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero))).Today
      .Should().Be(Season.Christmas);
    new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, 7, 14, 9, 0, 0, TimeSpan.Zero))).Today
      .Should().Be(Season.None);
  }

  [Fact]
  public void ReadTheDeviceLocalDateNotUtc()
  {
    // 23:30 on November 30 in New York is already December 1 in UTC: still no season there.
    var newYork = TimeZoneInfo.CreateCustomTimeZone("test-ny", TimeSpan.FromHours(-5), "NY", "NY");
    var calendar = new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, 12, 1, 4, 30, 0, TimeSpan.Zero), newYork));

    calendar.Today.Should().Be(Season.None);
  }

  [Fact]
  public void ShowAForcedSeasonWhateverTheDate()
  {
    var july = new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, 7, 14, 9, 0, 0, TimeSpan.Zero))) { Forced = Season.Christmas };
    var december = new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero))) { Forced = Season.None };

    july.Today.Should().Be(Season.Christmas);
    december.Today.Should().Be(Season.None);
  }
}

/// <summary>A clock stopped at one moment, in a given local time zone (UTC unless given).</summary>
public sealed class FixedTime(DateTimeOffset now, TimeZoneInfo? zone = null) : TimeProvider
{
  public override DateTimeOffset GetUtcNow() => now;

  public override TimeZoneInfo LocalTimeZone => zone ?? TimeZoneInfo.Utc;
}
