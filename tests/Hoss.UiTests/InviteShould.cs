using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// The lobby's INVITE and COPY LINK under the code: the table's link (<c>/games/{id}</c>, which already opens the
/// lobby) goes to the system share sheet (the browser's Web Share API, or the host's in the iOS app) or the clipboard.
/// </summary>
public sealed class InviteShould : UiTest
{
  private const int Code = 4242;
  private const string Module = "./_content/Hoss.Ui/Components/InviteLinks/InviteLinks.razor.js";
  private const string Link = "http://localhost/games/4242";

  private IRenderedComponent<Lobby> Open()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}?playerId=1");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=ready]"));
    return cut;
  }

  [Fact]
  public void OfferCopyLinkUnderTheCode()
  {
    var cut = Open();

    TextOf(cut.Find("[data-testid=copy-link]")).Should().Be("COPY LINK");
  }

  [Fact]
  public void SuggestACallToWhoeverInvitesWhileASeatIsFree()
  {
    var cut = Open();

    TextOf(cut.Find("[data-testid=call-first]")).Should().Be("Want to talk? Start a call first, then invite.");
  }

  [Fact]
  public void SuggestNoCallToSomeoneNotSeatedYet()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}");

    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));

    cut.WaitForAssertion(() => cut.Find("[data-testid=join-EastWest]"));
    cut.FindAll("[data-testid=call-first]").Should().BeEmpty();
  }

  [Fact]
  public void SuggestNoCallOnceTheTableIsFull()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1), Player(3, "Carol", 2), Player(4, "Dan", 3));
    Navigation.NavigateTo($"/games/{Code}?playerId=1");

    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));

    cut.WaitForAssertion(() => cut.Find("[data-testid=ready]"));
    cut.FindAll("[data-testid=call-first]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveInviteOutWhereTheBrowserHasNoShareSheet()
  {
    JSInterop.SetupModule(Module).Setup<bool>("canShare").SetResult(false);

    var cut = Open();

    cut.FindAll("[data-testid=invite]").Should().BeEmpty();
    cut.Find("[data-testid=copy-link]");
  }

  [Fact]
  public void OfferInviteWhereTheBrowserCanShare()
  {
    JSInterop.SetupModule(Module).Setup<bool>("canShare").SetResult(true);

    var cut = Open();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=invite]")).Should().Be("INVITE"));
  }

  [Fact]
  public void HandTheTablesLinkToThePage()
  {
    var module = JSInterop.SetupModule(Module);
    module.Setup<bool>("canShare").SetResult(true);

    var cut = Open();

    cut.WaitForAssertion(() => module.Invocations["wire"].Should().NotBeEmpty());
    var wire = module.Invocations["wire"].Last();
    wire.Arguments[1].Should().Be(Link);
    ((string)wire.Arguments[2]!).Should().Contain(Code.ToString());
  }

  [Fact]
  public void ShareThroughTheHostInTheApp()
  {
    var shared = new List<(Uri Link, string Title)>();
    Services.AddSingleton(new Sharing((link, title) =>
    {
      shared.Add((link, title));
      return Task.CompletedTask;
    }));

    var cut = Open();
    cut.Find("[data-testid=invite]").Click();

    shared.Should().ContainSingle();
    shared[0].Link.Should().Be(new Uri(Link));
    shared[0].Title.Should().Contain(Code.ToString());
  }

  [Fact]
  public async Task SayTheLinkWasCopiedForAMoment()
  {
    var cut = Open();
    var invite = cut.FindComponent<InviteLinks>();

    await cut.InvokeAsync(() => invite.Instance.Copied());

    TextOf(cut.Find("[data-testid=copy-link]")).Should().Be("COPIED");
    Clock.Advance(TimeSpan.FromSeconds(3));
    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=copy-link]")).Should().Be("COPY LINK"));
  }
}
