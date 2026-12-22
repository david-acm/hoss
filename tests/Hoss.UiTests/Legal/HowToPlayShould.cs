using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Pages.Legal;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The public guide to the game, one address a language (<c>/how-to-play</c>, <c>/como-jugar</c>): the shared rules
/// summary, then what it leaves out, with the trump order in cards. docs/rules.md is its only source.
/// </summary>
public sealed class HowToPlayShould : UiTest
{
  private IRenderedComponent<IComponent> Open(string path) =>
    path == "/como-jugar" ? Render<ComoJugar>() : Render<HowToPlay>();

  [Theory]
  [InlineData("/how-to-play", "en", "How to play Hoss")]
  [InlineData("/como-jugar", "es", "Cómo jugar Hoss")]
  public void SpeakTheLanguageOfItsAddress(string path, string language, string heading)
  {
    var page = Open(path);

    TextOf(page.Find("h1")).Should().Be(heading);
    page.Find("[data-testid=how-to-play]").GetAttribute("lang").Should().Be(language);
  }

  [Theory]
  [InlineData("/how-to-play", "/como-jugar", "es", "Leer en español")]
  [InlineData("/como-jugar", "/how-to-play", "en", "Read in English")]
  public void LeadToTheOtherLanguage(string path, string other, string language, string label)
  {
    var link = Open(path).Find("[data-testid=other-language]");

    link.GetAttribute("href").Should().Be(other);
    link.GetAttribute("hreflang").Should().Be(language);
    link.GetAttribute("lang").Should().Be(language);
    TextOf(link).Should().Be(label);
  }

  [Theory]
  [InlineData("/how-to-play", "right bar")]
  [InlineData("/como-jugar", "bar derecho")]
  public void ShareTheGamesOwnSummaryOfTheRules(string path, string bar)
  {
    var page = Open(path);

    page.FindComponents<HowHossWorks>().Should().ContainSingle();
    TextOf(page.Find("[data-testid=rules]")).Should().Contain(bar);
  }

  /// <summary>rules.md, 6: the right bar, the left bar, then A K Q 10 9 of trump; the left bar's own suit has no jack.</summary>
  [Fact]
  public void ShowTheTrumpOrderInCards()
  {
    var page = Open("/how-to-play");

    page.FindAll("[data-part=Trump] [data-testid^=card-]").Select(c => c.GetAttribute("data-testid"))
      .Should().Equal("card-JS", "card-JC", "card-AS", "card-KS", "card-QS", "card-10S", "card-9S");
    page.FindAll("[data-part=OtherSuits] [data-testid=ladder-missing]").Should().ContainSingle();
  }

  [Theory]
  [InlineData("/how-to-play", "How to play Hoss")]
  [InlineData("/como-jugar", "Cómo jugar Hoss")]
  public void TitleTheTab(string path, string start)
  {
    var title = Open(path).FindComponent<PageTitle>();

    Render(title.Instance.ChildContent!).Markup.Should().StartWith(start);
  }

  [Theory]
  [InlineData("/how-to-play")]
  [InlineData("/como-jugar")]
  public void NameItsPublicAddressInThePagesHead(string path)
  {
    var head = Open(path).FindComponent<HeadContent>();

    Render(head.Instance.ChildContent!).Find("link[rel=canonical]").GetAttribute("href").Should().Be($"https://playhoss.app{path}");
  }

  [Fact]
  public void LinkToTheFullRulesAndTheGame()
  {
    var page = Open("/how-to-play");

    page.FindAll("a[href$='docs/rules.md']").Should().NotBeEmpty();
    page.FindAll("a[href='/']").Should().NotBeEmpty();
  }

  [Theory]
  [InlineData(Language.English, "/how-to-play", "How to play")]
  [InlineData(Language.Spanish, "/como-jugar", "Cómo jugar")]
  public void BeOneQuietLinkAtTheLandingPagesFoot(Language language, string href, string label)
  {
    var link = Render<Home>(p => p.AddCascadingValue(Words.For(language))).Find(".foot [data-testid=how-to-play-link]");

    link.GetAttribute("href").Should().Be(href);
    TextOf(link).Should().Be(label);
  }

  [Fact]
  public void BeLinkedFromTheSupportPage()
  {
    Render<Support>().FindAll("[data-testid=support-rules] a[href='/how-to-play']").Should().ContainSingle();
  }
}
