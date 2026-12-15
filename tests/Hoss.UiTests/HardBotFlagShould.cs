using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The Hard bot is offered only while the <see cref="HossFeatures.HardBot"/> flag is on: in the landing page's
/// PLAY WITH BOTS sheet, the lobby's + ADD BOT sheet and the table's "Replace with a bot" levels.
/// </summary>
public sealed class HardBotFlagShould : UiTest
{
  private void HardBot(bool on) => Flags.Set(new Dictionary<string, bool> { [HossFeatures.HardBot] = on });

  private IEnumerable<string> LandingLevels()
  {
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input("Alice");
    cut.Find("[data-testid=play-bots]").Click();
    return cut.FindAll("[data-testid^=bot-level-]").Select(b => b.GetAttribute("data-testid")!);
  }

  private IEnumerable<string> LobbyLevels()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}?playerId=1");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForElement("[data-testid=add-bot-EastWest]").Click();
    return cut.FindAll("[data-testid^=bot-level-]").Select(b => b.GetAttribute("data-testid")!);
  }

  private IEnumerable<string> ReplaceLevels()
  {
    var game = AnasTurnToFollowSpades();
    Api.Game = game with { Players = [.. game.Players.Select(p => p.Seat == 3 ? p with { Left = true } : p)] };
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForElement("[data-testid=replace-seat-3]").Click();
    return cut.FindAll("[data-testid=replace-level]").Select(b => TextOf(b));
  }

  [Fact]
  public void OfferHardWhenPlayingWithBotsWhileTheFlagIsOn()
  {
    HardBot(true);
    LandingLevels().Should().Contain("bot-level-Hard");
  }

  [Fact]
  public void NotOfferHardWhenPlayingWithBotsWhileTheFlagIsOff()
  {
    HardBot(false);
    LandingLevels().Should().NotContain("bot-level-Hard").And.Contain("bot-level-Medium");
  }

  [Fact]
  public void OfferHardWhenAddingABotInTheLobbyWhileTheFlagIsOn()
  {
    HardBot(true);
    LobbyLevels().Should().Contain("bot-level-Hard");
  }

  [Fact]
  public void NotOfferHardWhenAddingABotInTheLobbyWhileTheFlagIsOff()
  {
    HardBot(false);
    LobbyLevels().Should().NotContain("bot-level-Hard").And.Contain("bot-level-Medium");
  }

  [Fact]
  public void OfferHardWhenReplacingASeatWhileTheFlagIsOn()
  {
    HardBot(true);
    ReplaceLevels().Should().Contain("HARD");
  }

  [Fact]
  public void NotOfferHardWhenReplacingASeatWhileTheFlagIsOff()
  {
    HardBot(false);
    ReplaceLevels().Should().Equal("EASY", "MEDIUM");
  }
}
