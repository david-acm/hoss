using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.ReplaceWithBot;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// Leaving a game in play: the table's own Leave game button (beside the ⓘ) and its confirmation, the seat that waits (LEFT, and "Replace with a
/// bot" for the people still at the table), the pause in the status line, and the way back for the one who left.
/// </summary>
public sealed class LeaveGameShould : UiTest
{
  /// <summary>The mock-up's moment with Dee (seat 3, on Ana's right) gone, and it is Dee's move when <paramref name="deesTurn"/>.</summary>
  private static GameResponse DeeLeft(bool deesTurn = false, BotLevel? standIn = null)
  {
    var game = AnasTurnToFollowSpades();
    return game with
    {
      Players = [.. game.Players.Select(p => p.Seat == 3 ? p with { Left = true, Bot = standIn, Name = standIn is null ? "Dee" : "Ada" } : p)],
      CurrentSeat = deesTurn ? 3 : game.CurrentSeat,
      CurrentTrick = deesTurn ? new TrickView(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S"))], null) : game.CurrentTrick,
    };
  }

  private IRenderedComponent<Game> Table(GameResponse game, int playerId = 1)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    return Render<Game>(p => p.Add(g => g.GameId, Code));
  }

  private const string ConfirmText =
    "Leave the game? A player at the table can give your seat to a bot; you can come back from the home page.";

  [Fact]
  public void OfferLeavingBesideTheGameInfoButton()
  {
    var cut = Table(AnasTurnToFollowSpades());

    var leave = cut.WaitForElement("[data-testid=score-bar] [data-testid=leave-game]");
    leave.GetAttribute("aria-label").Should().Be("Leave game");
    leave.GetAttribute("aria-haspopup").Should().Be("dialog");
    leave.GetAttribute("aria-expanded").Should().Be("false");
    leave.ClassList.Should().Contain("corner", "it has the ⓘ button's size, shape and look");
    cut.Find("[data-testid=game-info]").ClassList.Should().Contain("corner");
  }

  [Fact]
  public void AskFirstAndNeverLeaveOnASingleTap()
  {
    var cut = Table(AnasTurnToFollowSpades());

    cut.WaitForElement("[data-testid=leave-game]").Click();

    var box = cut.Find("[data-testid=leave-confirm-box]");
    box.GetAttribute("role").Should().Be("alertdialog");
    box.GetAttribute("aria-modal").Should().Be("true");
    TextOf(cut.Find("[data-testid=leave-confirm-text]")).Should().Be(ConfirmText);
    cut.Find("[data-testid=leave-game]").GetAttribute("aria-expanded").Should().Be("true");
    Api.Requests.Should().NotContain(r => r.PathAndQuery.EndsWith("/leave"));
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId=1");
  }

  [Fact]
  public void LeaveTheGameAndGoHomeOnceConfirmed()
  {
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/1/leave", new { gameId = Code, playerId = 1, seat = 0 });
    var cut = Table(AnasTurnToFollowSpades());

    cut.WaitForElement("[data-testid=leave-game]").Click();
    cut.Find("[data-testid=leave-confirm]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be("http://localhost/"));
    Api.Requests.Should().Contain(r => r.Method == HttpMethod.Post && r.PathAndQuery == $"/api/games/{Code}/players/1/leave");
    cut.FindAll("[data-testid=leave-guard]").Should().BeEmpty("the player already said LEAVE once");
  }

  [Fact]
  public void StayAtTheTableWhenThePlayerThinksBetterOfIt()
  {
    var cut = Table(AnasTurnToFollowSpades());

    cut.WaitForElement("[data-testid=leave-game]").Click();
    cut.Find("[data-testid=leave-cancel]").Click();

    cut.FindAll("[data-testid=leave-confirm-box]").Should().BeEmpty();
    Api.Requests.Should().NotContain(r => r.PathAndQuery.EndsWith("/leave"));
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId=1");
  }

  [Fact]
  public void StayAtTheTableAndSayWhyWhenTheLeaveIsRefused()
  {
    Api.Reject(HttpMethod.Post, $"/api/games/{Code}/players/1/leave", nameof(PlayerLeftTheGame));
    var cut = Table(AnasTurnToFollowSpades());

    cut.WaitForElement("[data-testid=leave-game]").Click();
    cut.Find("[data-testid=leave-confirm]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").ClassList.Should().Contain("error"));
    cut.FindAll("[data-testid=leave-confirm-box]").Should().BeEmpty();
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId=1");
  }

  [Fact]
  public void StayAtTheTableOnEscape()
  {
    var cut = Table(AnasTurnToFollowSpades());

    cut.WaitForElement("[data-testid=leave-game]").Click();
    cut.Find("[data-testid=leave-confirm-box]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

    cut.FindAll("[data-testid=leave-confirm-box]").Should().BeEmpty();
    Api.Requests.Should().NotContain(r => r.PathAndQuery.EndsWith("/leave"));
  }

  [Fact]
  public void OfferLeavingBeforeTheFirstDeal()
  {
    var cut = Table(Dealt(GameStage.ReadyToDeal));

    cut.WaitForElement("[data-testid=leave-game]").Should().NotBeNull();
  }

  [Fact]
  public void NotOfferLeavingToSomeoneWatching()
  {
    Api.Game = AnasTurnToFollowSpades();
    Navigation.NavigateTo($"/games/{Code}/play");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));

    cut.WaitForElement("[data-testid=game-info]");
    cut.FindAll("[data-testid=leave-game]").Should().BeEmpty();
  }

  [Fact]
  public void NotOfferLeavingAgainToThePlayerWhoLeft()
  {
    var cut = Table(DeeLeft() with { Hand = [] }, playerId: 4);

    cut.WaitForElement("[data-testid=come-back]");
    cut.FindAll("[data-testid=leave-game]").Should().BeEmpty();
  }

  [Fact]
  public void MarkTheSeatOfAPlayerWhoLeft()
  {
    var cut = Table(DeeLeft());

    var badge = cut.WaitForElement("[data-testid=table-seat-right] [data-testid=seat-badge-3]");
    badge.QuerySelector("[data-testid=left-tag]")!.TextContent.Should().Be("LEFT");
    badge.GetAttribute("aria-label").Should().Contain("left the game");
    cut.FindAll("[data-testid=table-seat-left] [data-testid=left-tag]").Should().BeEmpty();
  }

  [Fact]
  public void OfferThePeopleAtTheTableToGiveTheSeatToABot()
  {
    var cut = Table(DeeLeft());

    var replace = cut.WaitForElement("[data-testid=table-seat-right] [data-testid=replace-seat-3]");
    TextOf(replace).Should().Be("Replace with a bot");
    replace.Click();

    cut.FindAll("[data-testid=replace-level]").Select(b => TextOf(b)).Should().Equal("EASY", "MEDIUM");
  }

  [Fact]
  public void GiveTheSeatToTheBotLevelPicked()
  {
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/1/replace-with-bot", new ReplaceWithBotResponse(Code, 3, "Ada", BotLevel.Easy));
    var cut = Table(DeeLeft());

    cut.WaitForElement("[data-testid=replace-seat-3]").Click();
    cut.FindAll("[data-testid=replace-level]")[0].Click();

    cut.WaitForAssertion(() => Api.BodyOf<ReplaceWithBotRequest>(HttpMethod.Post, $"/api/games/{Code}/players/1/replace-with-bot")
      .Should().Be(new ReplaceWithBotRequest(3, BotLevel.Easy)));
  }

  [Fact]
  public void ShowAStandInBotAsABotWithNothingToReplace()
  {
    var cut = Table(DeeLeft(standIn: BotLevel.Easy));

    var seat = cut.WaitForElement("[data-testid=table-seat-right]");
    seat.QuerySelector("[data-testid=bot-marker]").Should().NotBeNull();
    TextOf(seat.QuerySelector("[data-testid=seat-badge-3] .name")!).Should().Be("Ada");
    seat.QuerySelector("[data-testid=left-tag]").Should().BeNull();
    seat.QuerySelector("[data-testid=replace-seat-3]").Should().BeNull();
  }

  [Fact]
  public void ExplainThePauseWhileTheTableWaitsForTheSeat()
  {
    var cut = Table(DeeLeft(deesTurn: true));

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").TextContent.Should().Be("DEE LEFT · WAITING FOR A BOT"));
  }

  [Fact]
  public void OfferThePlayerWhoLeftTheirSeatBack()
  {
    var cut = Table(DeeLeft() with { Hand = [] }, playerId: 4);

    var back = cut.WaitForElement("[data-testid=come-back]");
    TextOf(back).Should().Be("COME BACK TO YOUR SEAT");
    cut.FindAll("[data-testid=replace-seat-3]").Should().BeEmpty();
    cut.FindAll("[data-testid=my-badge]").Should().BeEmpty();
  }

  [Fact]
  public void OfferTheSeatBackEvenAfterABotTookIt()
  {
    var cut = Table(DeeLeft(standIn: BotLevel.Medium) with { Hand = [] }, playerId: 4);

    TextOf(cut.WaitForElement("[data-testid=come-back]")).Should().Be("COME BACK TO YOUR SEAT");
    cut.Find("[data-testid=status]").TextContent.Should().Be("YOU LEFT · ADA PLAYS YOUR SEAT");
  }

  [Fact]
  public void TakeTheSeatBackWhenThePlayerComesBack()
  {
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/4/return", new { gameId = Code, playerId = 4, seat = 3 });
    var cut = Table(DeeLeft() with { Hand = [] }, playerId: 4);

    cut.WaitForElement("[data-testid=come-back]").Click();

    cut.WaitForAssertion(() => Api.Requests.Should().Contain(r => r.Method == HttpMethod.Post && r.PathAndQuery == $"/api/games/{Code}/players/4/return"));
  }

  [Fact]
  public void NotOfferABotToSomeoneWatching()
  {
    Api.Game = DeeLeft();
    Navigation.NavigateTo($"/games/{Code}/play");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));

    cut.WaitForElement("[data-testid=table-seat-right] [data-testid=left-tag]");
    cut.FindAll("[data-testid=replace-seat-3]").Should().BeEmpty();
  }
}
