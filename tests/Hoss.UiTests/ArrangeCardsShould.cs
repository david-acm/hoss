using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The order of your cards on the table (#498): the automatic order until you drag a card, then yours until RESET, the next
/// deal or a reload. The viewer is Ana (player 1, seat 0).
/// </summary>
public sealed class ArrangeCardsShould : UiTest
{
  private const int Ana = 1;

  private static readonly string[] Dealt6 = ["JS", "JC", "KS", "QS", "AH", "9D"];

  private long _version;

  private GameResponse Bidding(int hand = 1) =>
    Dealt(GameStage.Bidding, dealer: 3, current: 1, Dealt6) with { HandNumber = hand, Version = ++_version };

  private GameResponse SpadesNamed() => Playing(Dealt6, current: 1, leader: 1, plays: []) with { HandNumber = 1, Trump = Suit.Spades, Version = ++_version };

  private IRenderedComponent<Game> Open(GameResponse game, int player = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={player}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private async Task ChangeAsync(IRenderedComponent<Game> cut, GameResponse game)
  {
    Api.Game = game;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => Session.Game!.Version.Should().Be(game.Version));
  }

  private static string[] Order(IRenderedComponent<Game> cut) =>
    [.. cut.FindAll("[data-testid=hand] > [data-testid^=card-]").Select(c => c.GetAttribute("data-testid")!["card-".Length..])];

  [Fact]
  public async Task SortAnUntouchedHandAgainWhenTrumpIsNamed()
  {
    var cut = Open(Bidding());
    Order(cut).Should().Equal("KS", "QS", "JS", "AH", "JC", "9D");

    await ChangeAsync(cut, SpadesNamed());

    Order(cut).Should().Equal("JS", "JC", "KS", "QS", "AH", "9D");
  }

  [Fact]
  public async Task SortTheCardReceivedInASwapIntoAnUntouchedHand()
  {
    var cut = Open(HossSwap(["JS", "JC", "QS", "AH", "9D"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)) with { Version = ++_version });

    await ChangeAsync(cut, Playing(["JS", "JC", "QS", "AH", "9D", "KS"], current: 0, leader: 0, plays: []) with { HandNumber = 4, Trump = Suit.Spades, Version = ++_version });

    Order(cut).Should().Equal("JS", "JC", "KS", "QS", "AH", "9D");
  }

  private static Task DropAsync(IRenderedComponent<Game> cut, params string[] order) =>
    cut.InvokeAsync(() => cut.FindComponent<Hand>().Instance.Arrange(order));

  private static bool OffersReset(IRenderedComponent<Game> cut) => cut.FindAll("[data-testid=reset-order]").Count > 0;

  private static readonly string[] Mine = ["9D", "KS", "QS", "JS", "AH", "JC"];

  [Fact]
  public async Task KeepYourOrderThroughTheBiddingAndTrumpUntilReset()
  {
    var cut = Open(Bidding());
    OffersReset(cut).Should().BeFalse();

    await DropAsync(cut, Mine);
    Order(cut).Should().Equal(Mine);
    OffersReset(cut).Should().BeTrue();

    await ChangeAsync(cut, SpadesNamed());
    Order(cut).Should().Equal(Mine);

    cut.Find("[data-testid=reset-order]").Click();
    Order(cut).Should().Equal("JS", "JC", "KS", "QS", "AH", "9D");
    OffersReset(cut).Should().BeFalse();
    TextOf(cut.Find("[data-testid=hand-says]")).Should().Be("Your cards are back in the automatic order.");
  }

  [Fact]
  public async Task TellNobodyOfYourOrder()
  {
    var cut = Open(Bidding());
    var before = Api.Requests.Count;

    await DropAsync(cut, Mine);
    cut.Find("[data-testid=reset-order]").Click();

    Api.Requests.Count.Should().Be(before);
  }

  [Fact]
  public async Task HideResetOnceTheCardsAreBackByHand()
  {
    var cut = Open(Bidding());
    await DropAsync(cut, Mine);

    await DropAsync(cut, "KS", "QS", "JS", "AH", "JC", "9D");
    OffersReset(cut).Should().BeFalse();

    // And it is the automatic order again, not an arrangement that happens to look like it.
    await ChangeAsync(cut, SpadesNamed());
    Order(cut).Should().Equal("JS", "JC", "KS", "QS", "AH", "9D");
  }

  [Fact]
  public async Task CloseUpTheRestWhenACardIsPlayed()
  {
    var cut = Open(SpadesNamed());
    await DropAsync(cut, Mine);

    await ChangeAsync(cut, Playing(["JS", "JC", "KS", "AH", "9D"], current: 1, leader: 0, plays: [(0, "QS")]) with { HandNumber = 1, Trump = Suit.Spades, Version = ++_version });

    Order(cut).Should().Equal("9D", "KS", "JS", "AH", "JC");
  }

  [Fact]
  public async Task PutTheCardReceivedInASwapAtTheRightEndOfAnArrangedHand()
  {
    var cut = Open(HossSwap(Dealt6) with { Version = ++_version });
    await DropAsync(cut, Mine);

    var ask = new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades);
    await ChangeAsync(cut, HossSwap(["JS", "JC", "KS", "QS", "AH"], ask) with { Version = ++_version });
    Order(cut).Should().Equal("KS", "QS", "JS", "AH", "JC");

    await ChangeAsync(cut, Playing(["JS", "JC", "KS", "QS", "AH", "AS"], current: 0, leader: 0, plays: []) with { HandNumber = 4, Trump = Suit.Spades, Version = ++_version });
    Order(cut).Should().Equal("KS", "QS", "JS", "AH", "JC", "AS");
  }

  [Fact]
  public async Task GoBackToTheAutomaticOrderAtTheNextDeal()
  {
    var cut = Open(Bidding());
    await DropAsync(cut, Mine);

    await ChangeAsync(cut, Bidding(hand: 2));

    Order(cut).Should().Equal("KS", "QS", "JS", "AH", "JC", "9D");
    OffersReset(cut).Should().BeFalse();
  }

  [Fact]
  public async Task NotDealTheCardsAgainAsTheyAreMoved()
  {
    // The deal's motion stays on the cards all through the bidding: an element that moves in the page would play it again.
    var cut = Open(Dealt(GameStage.ReadyToDeal) with { HandNumber = 9, Version = ++_version });
    await ChangeAsync(cut, Bidding(hand: 10));
    cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().HaveCount(6);

    await DropAsync(cut, Mine);
    cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().BeEmpty();

    cut.Find("[data-testid=reset-order]").Click();
    cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().BeEmpty();
  }

  [Fact]
  public async Task ChooseAndPlayByTapInAnArrangedHand()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await DropAsync(cut, "KS", "JH", "10S", "JD", "AH");

    cut.Find("[data-testid=card-KS]").Click();
    cut.Find("[data-testid=card-KS]").GetAttribute("data-state").Should().Be("selected");
    Order(cut).Should().Equal("KS", "JH", "10S", "JD", "AH");
  }

  [Fact]
  public async Task SayResetInSpanish()
  {
    Api.Game = Bidding();
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code).AddCascadingValue(Words.Spanish));
    cut.WaitForAssertion(() => cut.Find("[data-testid=hand]"));

    await DropAsync(cut, Mine);

    var reset = cut.Find("[data-testid=reset-order]");
    (TextOf(reset), reset.GetAttribute("aria-label")).Should().Be(("ORDENAR", "Ordenar tus cartas automáticamente"));
    TextOf(cut.Find("[data-testid=arrange-cards]")).Should().Be("Cambiar el orden de tus cartas");
  }
}
