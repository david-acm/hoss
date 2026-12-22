using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Pages.Legal;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The website's Ko-fi tip link (issue 305): "Support Hoss" at the foot of the landing page and a short paragraph on
/// /support, only when the web host has a tip link and never in the iOS app, which must not show an outside payment
/// link. The harness's <see cref="Tips"/> is the web host's, with a link.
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
  public void OfferSupportHossAtTheFootInANewTab()
  {
    var link = Render<LegalLinks>().Find("a[data-testid=tip-link]");

    link.GetAttribute("href").Should().Be(Link.ToString());
    link.TextContent.Should().Be("Support Hoss");
    link.GetAttribute("target").Should().Be("_blank");
  }

  [Fact]
  public void SaySupportHossInSpanishToo()
  {
    Render<LegalLinks>(p => p.AddCascadingValue(Words.Spanish))
      .Find("a[data-testid=tip-link]").TextContent.Should().Be("Apoya a Hoss");
  }

  [Fact]
  public void LeaveTheFootAloneWithoutALink()
  {
    NoLink();

    Render<LegalLinks>().FindAll("[data-testid=tip-link]").Should().BeEmpty();
  }

  [Fact]
  public void NeverShowTheFootLinkInTheApp()
  {
    NativeHost();

    Render<LegalLinks>().FindAll("[data-testid=tip-link]").Should().BeEmpty();
  }

  [Fact]
  public void SayOnTheSupportPageThatTipsPayForTheServer()
  {
    var tips = Render<Support>().Find("[data-testid=support-tips]");

    TextOf(tips).Should().Contain("free").And.Contain("no ads").And.Contain("server");
    tips.QuerySelector($"a[href='{Link}']").Should().NotBeNull("the paragraph links to the tip page");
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
