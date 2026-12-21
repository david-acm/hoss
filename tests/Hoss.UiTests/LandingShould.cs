using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The landing page: a name, then two ways to play (PLAY WITH FRIENDS, PLAY WITH BOTS), and the GOT A CODE? field for a
/// player who was given a code (JoinByCodeShould). The tiles never sit disabled: a tap without a name asks for it.
/// </summary>
public sealed class LandingShould : UiTest
{
  private IRenderedComponent<Home> Named(string name)
  {
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input(name);
    return cut;
  }

  [Fact]
  public void OfferExactlyTwoWaysToPlay()
  {
    var cut = Render<Home>();

    cut.FindAll("[data-testid^=play-]").Select(e => e.GetAttribute("data-testid")).Should().Equal("play-friends", "play-bots");
    TextOf(cut.Find("[data-testid=play-friends]")).Should().Contain("PLAY WITH FRIENDS").And.Contain("New table · invite by code");
    TextOf(cut.Find("[data-testid=play-bots]")).Should().Contain("PLAY WITH BOTS").And.Contain("Deal now · Easy or Medium");
  }

  /// <summary>
  /// The PLAY WITH BOTS tile names the levels its sheet offers: Hard joins them while the HardBot flag is on (owner,
  /// from the App Store screenshots), and the line stays as it was while it is off.
  /// </summary>
  [Theory]
  [InlineData(false, "Deal now · Easy or Medium")]
  [InlineData(true, "Deal now · Easy, Medium or Hard")]
  public void NameTheBotLevelsTheSheetOffers(bool hardBot, string line)
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.HardBot] = hardBot });

    var cut = Render<Home>();

    TextOf(cut.Find("[data-testid=play-bots] .tile-sub")).Should().Be(line);
  }

  /// <summary>
  /// The owner: a YOUR NAME label over a field whose placeholder already says "Your name" is said twice. The field keeps
  /// its name for a screen reader (a label only read out), and nothing on the page shows it.
  /// </summary>
  [Fact]
  public void NameTheFieldOnlyForAScreenReader()
  {
    var cut = Render<Home>();

    var label = cut.Find("label[for=name]");
    TextOf(label).Should().Be("Your name");
    label.ClassList.Should().Contain("read-only-label", "the label is read out, never shown");
    cut.Find("input#name").GetAttribute("placeholder").Should().Be("Your name");
    cut.Markup.Should().NotContain("YOUR NAME", "the placeholder says it once");
  }

  [Fact]
  public void KeepBothTilesEnabledWithoutAName()
  {
    var cut = Render<Home>();

    cut.Find("[data-testid=play-friends]").HasAttribute("disabled").Should().BeFalse();
    cut.Find("[data-testid=play-bots]").HasAttribute("disabled").Should().BeFalse();
  }

  [Theory]
  [InlineData("play-friends")]
  [InlineData("play-bots")]
  public void AskForTheNameFirstWhenATileIsTappedWithoutOne(string tile)
  {
    var cut = Render<Home>();
    cut.FindAll("[data-testid=name-first]").Should().BeEmpty();

    cut.Find($"[data-testid={tile}]").Click();

    TextOf(cut.Find("[data-testid=name-first]")).Should().Be("Your name first");
    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
    Api.Requests.Should().BeEmpty();
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void DropTheNameNudgeOnceANameIsTyped()
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=play-friends]").Click();

    cut.Find("input[placeholder='Your name']").Input("Alice");

    cut.FindAll("[data-testid=name-first]").Should().BeEmpty();
  }

  [Fact]
  public void FillBothTilesWhenThereIsNoGameToGoBackTo()
  {
    var cut = Render<Home>();

    cut.Find("[data-testid=play-friends]").ClassList.Should().Contain("filled");
    cut.Find("[data-testid=play-bots]").ClassList.Should().Contain("filled");
  }

  [Fact]
  public void SayWhenTheGameCouldNotBeCreated()
  {
    Api.Reply(HttpMethod.Post, "/api/games", System.Net.HttpStatusCode.InternalServerError);
    var cut = Named("Alice");

    cut.Find("[data-testid=play-friends]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("went wrong"));
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void SayTheServerCannotBeReachedWhenAGameCannotBeCreatedOffline()
  {
    // The iOS app opens on this page with no network: "the table shows where things stand" would mean nothing here.
    Api.Unreachable(HttpMethod.Post, "/api/games");
    var cut = Named("Alice");

    cut.Find("[data-testid=play-friends]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Be(GameSession.Unreachable));
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void TitleThePageWithTheHossLogo()
  {
    var title = Render<Home>().Find("h1");

    var logo = title.QuerySelector("[data-testid=logo]")!;
    logo.GetAttribute("role").Should().Be("img");
    logo.GetAttribute("aria-label").Should().Be("Hoss");
  }

  [Fact]
  public void LinkToThePrivacyPolicyAndHelpAtTheFoot()
  {
    var links = Render<Home>().Find("[data-testid=legal-links]");

    links.QuerySelector("a[href='/privacy']")!.TextContent.Should().Be("Privacy");
    links.QuerySelector("a[href='/support']")!.TextContent.Should().Be("Help");
  }

  // The /support page is the help page; "Support" read as the tip jar's "Support Hoss" (owner feedback on #373).
  [Fact]
  public void CallTheSupportPageHelpInSpanishToo()
  {
    var links = Render<Home>(p => p.AddCascadingValue(Words.Spanish)).Find("[data-testid=legal-links]");

    links.QuerySelector("a[href='/support']")!.TextContent.Should().Be("Ayuda");
  }

  [Fact]
  public void NotOfferTheOldCreateAndLevelButtons()
  {
    var cut = Render<Home>();

    cut.FindAll("[data-testid=create-game]").Should().BeEmpty();
    cut.FindAll("[data-testid^=play-bots-]").Should().BeEmpty();
  }
}
