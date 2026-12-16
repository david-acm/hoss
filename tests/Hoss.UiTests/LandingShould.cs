using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The landing page: a name, then two ways to play (PLAY WITH FRIENDS, PLAY WITH BOTS), and a quiet link for a
/// player who was given a code. The tiles never sit disabled: a tap without a name asks for it.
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
  public void KeepTheCodeFieldOutOfTheWayUntilAskedFor()
  {
    var cut = Render<Home>();

    cut.FindAll("input[placeholder='Game code']").Should().BeEmpty();
    cut.FindAll("[data-testid=join-by-code]").Should().BeEmpty();
    TextOf(cut.Find("[data-testid=show-join]")).Should().Be("Have a code? JOIN A GAME");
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
  public void OpenTheCodeFieldInPlaceFromTheJoinLink()
  {
    var cut = Render<Home>();

    cut.Find("[data-testid=show-join]").Click();

    cut.Find("input[placeholder='Game code']");
    cut.Find("[data-testid=join-by-code]").HasAttribute("disabled").Should().BeTrue("there is no code yet");
    cut.FindAll("[data-testid=show-join]").Should().BeEmpty();
  }

  [Fact]
  public void OpenTheLobbyOfTheCodeEntered()
  {
    var cut = Named("Bob");
    cut.Find("[data-testid=show-join]").Click();

    cut.Find("input[placeholder='Game code']").Input("654321");
    cut.Find("[data-testid=join-by-code]").Click();

    Navigation.Uri.Should().Be("http://localhost/games/654321");
    Api.Requests.Should().BeEmpty("the lobby, not the landing page, seats the player");
  }

  [Fact]
  public void AskForTheNameFirstWhenJoiningByCodeWithoutOne()
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=show-join]").Click();
    cut.Find("input[placeholder='Game code']").Input("654321");

    cut.Find("[data-testid=join-by-code]").Click();

    TextOf(cut.Find("[data-testid=name-first]")).Should().Be("Your name first");
    Navigation.Uri.Should().Be("http://localhost/");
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
  public void LinkToThePrivacyPolicyAndSupportAtTheFoot()
  {
    var links = Render<Home>().Find("[data-testid=legal-links]");

    links.QuerySelector("a[href='/privacy']")!.TextContent.Should().Be("Privacy");
    links.QuerySelector("a[href='/support']")!.TextContent.Should().Be("Support");
  }

  [Fact]
  public void NotOfferTheOldCreateAndLevelButtons()
  {
    var cut = Render<Home>();

    cut.FindAll("[data-testid=create-game]").Should().BeEmpty();
    cut.FindAll("[data-testid^=play-bots-]").Should().BeEmpty();
  }
}
