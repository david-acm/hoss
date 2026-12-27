using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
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
}
