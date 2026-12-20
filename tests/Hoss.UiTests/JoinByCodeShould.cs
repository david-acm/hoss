using System.Net;
using System.Text.Json;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The landing page's GOT A CODE? field (owner, landing 1 of 5): always there, under the two tiles. Game codes are six
/// digits, so the sixth digit is the tap that joins: the page checks the game exists (<c>GET /api/games/{code}</c>) and
/// opens its lobby, or says inline what is wrong and stays on the landing page.
/// </summary>
public sealed class JoinByCodeShould : UiTest
{
  private const int Code = 654321;

  private IRenderedComponent<Home> Landing(string name = "Bob")
  {
    var cut = Render<Home>();
    if (name.Length > 0)
      cut.Find("input#name").Input(name);
    return cut;
  }

  private void AGameIsOpen(int code = Code) => Api.Game = Game(code, Player(1, "Alice", 0));

  [Fact]
  public void ShowTheCodeFieldWithoutATapFirst()
  {
    var cut = Render<Home>();

    TextOf(cut.Find("label[for=code]")).Should().Be("GOT A CODE?");
    var field = cut.Find("input#code");
    field.GetAttribute("placeholder").Should().Be("6 digits · you join on the last");
    field.GetAttribute("inputmode").Should().Be("numeric");
    field.GetAttribute("maxlength").Should().Be("6");
    cut.FindAll("[data-testid=show-join]").Should().BeEmpty("the quiet JOIN A GAME link is gone");
    cut.FindAll("[data-testid=join-by-code]").Should().BeEmpty("the sixth digit joins: there is no JOIN button");
  }

  [Fact]
  public void WaitForTheSixthDigit()
  {
    AGameIsOpen();
    var cut = Landing();

    cut.Find("input#code").Input("65432");

    Api.Requests.Should().BeEmpty();
    Navigation.Uri.Should().Be("http://localhost/");
    cut.FindAll("[data-testid=code-error]").Should().BeEmpty();
  }

  [Fact]
  public void OpenTheLobbyAsTheSixthDigitIsTyped()
  {
    AGameIsOpen();
    var cut = Landing();

    cut.Find("input#code").Input("654321");

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}"));
    Api.Requests.Should().Contain(r => r.Method == HttpMethod.Get && r.PathAndQuery == $"/api/games/{Code}",
      "the game is looked up first, through the existing read");
    Api.Requests.Should().NotContain(r => r.PathAndQuery.EndsWith("/players"), "the lobby, not the landing page, seats the player");
  }

  [Fact]
  public void ReportTheCodeJoinAsAUsageEvent()
  {
    AGameIsOpen();
    var cut = Landing();

    cut.Find("input#code").Input("654321");

    cut.WaitForAssertion(() => Api.Usage.Should().Contain(("JoinByCode", null)));
  }

  [Fact]
  public void KeepOnlyTheDigitsTyped()
  {
    var cut = Landing();

    cut.Find("input#code").Input("12 a3");

    cut.Find("input#code").GetAttribute("value").Should().Be("123");
  }

  [Fact]
  public void SayInlineThatThereIsNoSuchGameAndStay()
  {
    var cut = Landing();

    cut.Find("input#code").Input("999999");

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=code-error]")).Should().Be("No game 999999. Check the code."));
    cut.Find("[data-testid=code-error]").GetAttribute("role").Should().Be("alert");
    Navigation.Uri.Should().Be("http://localhost/");
    Api.Usage.Should().BeEmpty("nothing was joined");
  }

  [Fact]
  public void SayInlineWhenTheServerCannotBeReached()
  {
    Api.Unreachable(HttpMethod.Get, $"/api/games/{Code}");
    var cut = Landing();

    cut.Find("input#code").Input("654321");

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=code-error]")).Should().Be("Can't reach the game server. Try again."));
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void SayInlineWhenTheServerFails()
  {
    Api.Reply(HttpMethod.Get, $"/api/games/{Code}", HttpStatusCode.InternalServerError);
    var cut = Landing();

    cut.Find("input#code").Input("654321");

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=code-error]")).Should().Be("Can't reach the game server. Try again."));
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void ClearTheErrorOnceTheCodeChanges()
  {
    var cut = Landing();
    cut.Find("input#code").Input("999999");
    cut.WaitForAssertion(() => cut.Find("[data-testid=code-error]"));

    cut.Find("input#code").Input("99999");

    cut.FindAll("[data-testid=code-error]").Should().BeEmpty();
  }

  [Fact]
  public void JoinOnceTheWrongCodeIsPutRight()
  {
    AGameIsOpen();
    Api.Reply(HttpMethod.Get, "/api/games/654329", HttpStatusCode.NotFound);
    var cut = Landing();
    cut.Find("input#code").Input("654329");
    cut.WaitForAssertion(() => cut.Find("[data-testid=code-error]"));

    cut.Find("input#code").Input("654321");

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}"));
  }

  /// <summary>Without a name the code still opens the lobby, which asks for one, as it does for an invite link.</summary>
  [Fact]
  public void OpenTheLobbyWithoutANameForTheLobbyToAskFor()
  {
    AGameIsOpen();
    var cut = Landing(name: "");

    cut.Find("input#code").Input("654321");

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}"));
  }

  [Fact]
  public void AskBeforeJoiningWhileAGameIsGoing()
  {
    const int Going = 1234;
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(JsonSerializer.Serialize(new RememberedSeat(Going, 1, "Ana", null), JsonSerializerOptions.Web));
    Api.Game = Game(Going, Player(1, "Ana", 0));
    var cut = Render<Home>();
    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    Api.Game = Game(Code, Player(1, "Alice", 0));

    cut.Find("input#code").Input("654321");

    cut.WaitForElement("[data-testid=resume-ask]");
    Navigation.Uri.Should().Be("http://localhost/");
    cut.Find("[data-testid=resume-ask-new]").Click();
    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}"));
  }
}
