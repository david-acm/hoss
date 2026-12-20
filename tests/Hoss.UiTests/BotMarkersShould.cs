using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>At the table a bot is told apart by a small marker next to its name, and nothing else changes.</summary>
public sealed class BotMarkersShould : UiTest
{
  /// <summary>The mock-up's moment with Ben (seat 1) an Easy bot and Cy (seat 2) a Medium one.</summary>
  private static GameResponse WithBots(GameResponse game) => game with
  {
    Players = [.. game.Players.Select(p => p.Seat switch
    {
      1 => p with { Bot = BotLevel.Easy },
      2 => p with { Bot = BotLevel.Medium },
      _ => p,
    })],
  };

  [Fact]
  public void MarkABotsSeatBadgeAndSayItsLevel()
  {
    var cut = Render<SeatBadge>(p => p.Add(s => s.Seat, 1).Add(s => s.Name, "Ben").Add(s => s.Bot, BotLevel.Easy));

    cut.Find("[data-testid=seat-badge-1] [data-testid=bot-marker]").GetAttribute("aria-label").Should().Be("Easy bot");
    cut.Find("[data-testid=seat-badge-1]").GetAttribute("aria-label").Should().Be("Ben, other team, Easy bot");
  }

  [Fact]
  public void LeaveAPersonsSeatBadgeUnmarked()
  {
    var cut = Render<SeatBadge>(p => p.Add(s => s.Seat, 1).Add(s => s.Name, "Ben"));

    cut.FindAll("[data-testid=bot-marker]").Should().BeEmpty();
  }

  [Fact]
  public void MarkTheBotsAroundTheTable()
  {
    Api.Game = WithBots(AnasTurnToFollowSpades());
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");

    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));

    cut.WaitForAssertion(() => cut.Find("[data-testid=table-seat-left] [data-testid=bot-marker]")
      .GetAttribute("aria-label").Should().Be("Easy bot"));
    cut.Find("[data-testid=table-seat-top] [data-testid=bot-marker]").GetAttribute("aria-label").Should().Be("Medium bot");
    cut.FindAll("[data-testid=table-seat-right] [data-testid=bot-marker]").Should().BeEmpty();
  }

  [Fact]
  public void MarkTheBotsInTheInfoSheetsPlayerList()
  {
    var cut = Render<GameInfoSheet>(p => p
      .Add(s => s.Open, true)
      .Add(s => s.View, TableView.For(WithBots(AnasTurnToFollowSpades()), 1)));

    var score = cut.Find("[data-testid=sheet-score]");
    TextOf(score).Should().Contain("US · Ana & Cy").And.Contain("THEM · Ben & Dee");
    score.QuerySelectorAll("[data-testid=bot-marker]").Select(m => m.GetAttribute("aria-label"))
      .Should().Equal("Medium bot", "Easy bot");
  }

  [Fact]
  public void MarkTheBotsInTheDesktopSidePanel()
  {
    var cut = Render<TableInfo>(p => p.Add(s => s.View, TableView.For(WithBots(AnasTurnToFollowSpades()), 1)));

    var score = cut.Find("[data-testid=panel-score]");
    TextOf(score).Should().Contain("US · Ana & Cy").And.Contain("THEM · Ben & Dee");
    score.QuerySelectorAll("[data-testid=bot-marker]").Should().HaveCount(2);
  }
}
