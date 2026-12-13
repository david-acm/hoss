using Hoss.Features.CreateGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

public sealed class LandingShould : UiTest
{
  [Fact]
  public void KeepCreateAndJoinDisabledUntilANameIsEntered()
  {
    var cut = Render<Home>();

    cut.Find("[data-testid=create-game]").HasAttribute("disabled").Should().BeTrue();
    cut.Find("[data-testid=join-by-code]").HasAttribute("disabled").Should().BeTrue();

    cut.Find("input[placeholder='Your name']").Input("Alice");

    cut.Find("[data-testid=create-game]").HasAttribute("disabled").Should().BeFalse();
  }

  [Fact]
  public void CreateAGameAndOpenItsLobby()
  {
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(123456));
    var cut = Render<Home>();

    cut.Find("input[placeholder='Your name']").Input("Alice");
    cut.Find("[data-testid=create-game]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be("http://localhost/games/123456"));
    Session.Name.Should().Be("Alice");
  }

  [Fact]
  public void OpenTheLobbyOfTheCodeEntered()
  {
    var cut = Render<Home>();

    cut.Find("input[placeholder='Your name']").Input("Bob");
    cut.Find("input[placeholder='Game code']").Input("654321");
    cut.Find("[data-testid=join-by-code]").Click();

    Navigation.Uri.Should().Be("http://localhost/games/654321");
    Api.Requests.Should().BeEmpty("the lobby, not the landing page, seats the player");
  }

  [Fact]
  public void SayWhenTheGameCouldNotBeCreated()
  {
    Api.Reply(HttpMethod.Post, "/api/games", System.Net.HttpStatusCode.InternalServerError);
    var cut = Render<Home>();

    cut.Find("input[placeholder='Your name']").Input("Alice");
    cut.Find("[data-testid=create-game]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("went wrong"));
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void SayTheServerCannotBeReachedWhenAGameCannotBeCreatedOffline()
  {
    // The iOS app opens on this page with no network: "the table shows where things stand" would mean nothing here.
    Api.Unreachable(HttpMethod.Post, "/api/games");
    var cut = Render<Home>();

    cut.Find("input[placeholder='Your name']").Input("Alice");
    cut.Find("[data-testid=create-game]").Click();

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
}
