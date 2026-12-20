using Hoss.Features.GetFeatures;
using Hoss.Ui.Layout;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Hoss.UiTests.Seasons;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The page head's icon links (App.razor renders IconLinks statically, read on the server's clock per page load): the
/// Christmas set in season with the Christmas flag on, the standard set otherwise.
/// </summary>
public sealed class IconLinksShould : UiTest
{
  private void OnDate(int month, int day) =>
    Services.AddSingleton(new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero))));

  private string Href(IRenderedComponent<IconLinks> cut, string selector) => cut.Find(selector).GetAttribute("href")!;

  [Fact]
  public void LinkTheStandardIconsInJuly()
  {
    OnDate(7, 14);

    var cut = Render<IconLinks>();

    Href(cut, "link[rel=icon][type='image/svg+xml']").Should().Be("icons/favicon.svg");
    Href(cut, "link[rel=icon][type='image/png'][sizes='32x32']").Should().Be("icons/favicon-32.png");
    Href(cut, "link[rel=apple-touch-icon][sizes='180x180']").Should().Be("icons/apple-touch-icon.png");
  }

  [Fact]
  public void LinkTheChristmasIconsInSeason()
  {
    OnDate(12, 15);

    var cut = Render<IconLinks>();

    Href(cut, "link[rel=icon][type='image/svg+xml']").Should().Be("icons/christmas/favicon.svg");
    Href(cut, "link[rel=icon][type='image/png'][sizes='32x32']").Should().Be("icons/christmas/favicon-32.png");
    Href(cut, "link[rel=apple-touch-icon][sizes='180x180']").Should().Be("icons/christmas/apple-touch-icon.png");
  }

  [Fact]
  public void LinkTheStandardIconsInSeasonWithTheChristmasFlagOff()
  {
    OnDate(12, 15);
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Christmas] = false });

    var cut = Render<IconLinks>();

    Href(cut, "link[rel=icon][type='image/svg+xml']").Should().Be("icons/favicon.svg");
    Href(cut, "link[rel=apple-touch-icon]").Should().Be("icons/apple-touch-icon.png");
  }

  [Fact]
  public void RenderOnlyTheThreeLinks()
  {
    var cut = Render<IconLinks>();

    cut.FindAll("link").Should().HaveCount(3);
    cut.Markup.Should().NotContain("<div");
  }
}
