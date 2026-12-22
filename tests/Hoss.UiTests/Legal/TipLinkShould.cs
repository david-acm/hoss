using Hoss.Ui;
using Hoss.Ui.Pages.Legal;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The website's Ko-fi tip link (issue 305): a short Support Hoss paragraph on /support, only when the web host has a
/// tip link and never in the iOS app, which must not show an outside payment link. The harness's <see cref="Tips"/> is
/// the web host's, with a link. The landing page's foot keeps its TipJar entry (the Support Hoss sheet) and adds no
/// link: a phone's foot has no room for one more.
/// </summary>
public sealed class TipLinkShould : UiTest
{
  private static readonly Uri Link = new("https://example.test/support");

  private void NativeHost() => Services.AddSingleton(new Tips(
    loadOffers: () => Task.FromResult<IReadOnlyList<TipOffer>>([]),
    purchase: _ => Task.FromResult(TipResult.Unavailable),
    webLink: Link));

  private void NoLink() => Services.AddSingleton(new Tips());

  [Fact]
  public void SayOnTheSupportPageThatTipsPayForTheServer()
  {
    var tips = Render<Support>().Find("[data-testid=support-tips]");

    TextOf(tips).Should().Contain("free").And.Contain("no ads").And.Contain("server");
    tips.QuerySelector($"a[href='{Link}']").Should().NotBeNull("the paragraph links to the tip page");
  }

  /// <summary>The iOS app opens the site's /support in Safari with from=ios (ExternalLinks): no Ko-fi there either.</summary>
  [Fact]
  public void HideTheTipParagraphWhenTheAppOpenedThePage()
  {
    Navigation.NavigateTo("/support?from=ios");

    Render<Support>().FindAll("[data-testid=support-tips]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheSupportPageAloneWithoutALink()
  {
    NoLink();

    Render<Support>().FindAll("[data-testid=support-tips]").Should().BeEmpty();
  }

  [Fact]
  public void NeverShowTheSupportParagraphInTheApp()
  {
    NativeHost();

    Render<Support>().FindAll("[data-testid=support-tips]").Should().BeEmpty();
  }

  [Fact]
  public void UseHossKoFiPageWhenNothingIsConfigured()
  {
    Tips.WebLinkFrom(null).Should().Be(Tips.DefaultWebLink);
    Tips.DefaultWebLink.ToString().Should().Be("https://ko-fi.com/thehossgame");
  }

  [Theory]
  [InlineData("", null)]
  [InlineData("http://ko-fi.com/other", null)]
  [InlineData("https://ko-fi.com/other", "https://ko-fi.com/other")]
  public void UseTheConfiguredLinkOrNoneWhenSetEmpty(string configured, string? expected)
  {
    Tips.WebLinkFrom(configured).Should().Be(expected is null ? null : new Uri(expected));
  }
}
