using Hoss.Domain;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The app checks a name with the server's own rules (PlayerName) before it sends anything: a name too long or on the
/// blocklist is worded at once, in the page's language, and no game is opened for it.
/// </summary>
public sealed class NameRulesShould : UiTest
{
  private IRenderedComponent<Home> TriedToPlayWithFriendsAs(string name, Words words)
  {
    var cut = Render<Home>(p => p.AddCascadingValue(words));
    cut.Find("input#name").Input(name);
    cut.Find("[data-testid=play-friends]").Click();
    return cut;
  }

  [Theory]
  [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Keep your name to 30 characters.")]
  [InlineData("b1tch", "Please pick a different name.")]
  public void WordANameTheRulesTurnDownBeforeOpeningAGame(string name, string words)
  {
    var cut = TriedToPlayWithFriendsAs(name, Words.English);

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Trim().Should().Be(words));
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Theory]
  [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Usa un nombre de 30 caracteres como máximo.")]
  [InlineData("b1tch", "Elige otro nombre, por favor.")]
  public void WordItInSpanish(string name, string words)
  {
    var cut = TriedToPlayWithFriendsAs(name, Words.Spanish);

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Trim().Should().Be(words));
  }

  [Fact]
  public async Task OpenNoBotTableForANameTheRulesTurnDown()
  {
    Session.Name = new string('a', 31);

    (await Session.PlayWithBotsAsync(BotLevel.Easy)).Should().BeNull();

    Session.Error.Should().Be("Keep your name to 30 characters.");
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void TakeNoSeatInTheLobbyForANameTheRulesTurnDown()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Session.Name = "b1tch";
    Navigation.NavigateTo($"/games/{Code}");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=join-NorthSouth]"));

    cut.Find("[data-testid=join-NorthSouth]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Trim().Should().Be("Please pick a different name."));
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }
}
