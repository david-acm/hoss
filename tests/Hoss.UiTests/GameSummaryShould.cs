using Hoss.Domain;
using Hoss.Features.DealHand;
using Hoss.Features.GetGame;
using Hoss.Features.SummaryReady;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>The end of a hand (the summary modal) and the end of the game (the game-won screen).</summary>
public sealed class GameSummaryShould : UiTest
{
  private const int Ana = 1, Ben = 2, Dee = 4;

  /// <summary>The scored hands here were played with hearts trump (Tables.Scored).</summary>
  private static readonly string Hearts = Hoss.Ui.Table.CardText.Symbol(Suit.Hearts);

  /// <summary>How long the summary takes to fade out (the theme's quick motion).</summary>
  private static readonly TimeSpan Quick = Hoss.Ui.Table.StageTiming.For(Hoss.Ui.Theme.HossThemes.All[0]).Quick;

  /// <summary>How long everyone gets to read the summary before the dealer can deal (HandSummaryModal.CoolDown).</summary>
  private static readonly TimeSpan CoolDown = Hoss.Ui.Components.HandSummaryModal.CoolDown;

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }

  [Fact]
  public void LeadWithWhetherWeMadeItThenTheGameScore()
  {
    var cut = Open(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5, northSouth: 23, eastWest: 24));

    var modal = cut.Find("[data-testid=hand-summary]");
    modal.GetAttribute("role").Should().Be("dialog");
    modal.GetAttribute("aria-label").Should().Be("Hand result: WE MADE IT! +5");
    modal.ClassList.Should().Contain("made").And.Contain("ours");
    cut.Find("[data-testid=summary-hand]").TextContent.Should().Be("HAND 9");
    cut.Find("[data-testid=summary-headline]").TextContent.Should().Be("WE MADE IT!");
    cut.Find("[data-testid=summary-points]").TextContent.Should().Be("+5");
    cut.Find("[data-testid=summary-line]").TextContent.Should().Be($"You bid 4 {Hearts} · took 5");
    TextOf(cut.Find("[data-testid=summary-score-us]")).Should().Be("US 23 +5");
    TextOf(cut.Find("[data-testid=summary-score-them]")).Should().Be("THEM 24 ±0");
  }

  [Fact]
  public void SaySetPlainlyWhenWeWereSet()
  {
    var cut = Open(Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4, northSouth: 14, eastWest: 24));

    var modal = cut.Find("[data-testid=hand-summary]");
    modal.ClassList.Should().Contain("set");
    cut.Find("[data-testid=summary-headline]").TextContent.Should().Be("SET!");
    cut.Find("[data-testid=summary-points]").TextContent.Should().Be("−4");
    cut.FindAll("[data-testid=sparkles]").Should().BeEmpty("only a hand we made is celebrated");
  }

  [Fact]
  public void CelebrateOnlyAHandWeMade()
  {
    var ours = Open(Scored(bidder: 0, points: 5));
    ours.Find("[data-testid=sparkles]").GetAttribute("aria-hidden").Should().Be("true");
  }

  [Fact]
  public void ShowTheSameHandToTheOtherTeamAsTheirs()
  {
    var cut = Open(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5, northSouth: 23, eastWest: 24), Ben);

    cut.Find("[data-testid=summary-headline]").TextContent.Should().Be("THEY MADE IT");
    cut.Find("[data-testid=summary-line]").TextContent.Should().Be($"Ana bid 4 {Hearts} · took 5");
    TextOf(cut.Find("[data-testid=summary-score-us]")).Should().Be("US 24 ±0");
    TextOf(cut.Find("[data-testid=summary-score-them]")).Should().Be("THEM 23 +5");
    cut.FindAll("[data-testid=sparkles]").Should().BeEmpty();
  }

  // Owner decision 12: Ana's Hoss is set the moment the defenders take trick 2; the other four cards are never played.
  [Fact]
  public void SummariseAHossThatEndedAfterTheSecondTrick()
  {
    var game = Scored(bidder: 0, bid: Bid.Hoss, taken: 1, played: 2, points: -12, lone: 0, northSouth: 11, eastWest: 24) with
    {
      LastTrick = new TrickView(0, [new PlayView(0, Card.Parse("9H")), new PlayView(1, Card.Parse("AH")), new PlayView(3, Card.Parse("KH"))], WonBy: 1),
    };

    var cut = Open(game);

    cut.Find("[data-testid=summary-headline]").TextContent.Should().Be("SET!");
    cut.Find("[data-testid=summary-points]").TextContent.Should().Be("−12");
    cut.Find("[data-testid=summary-line]").TextContent.Should().Be($"Your Hoss {Hearts} · took 1 of 2");
    TextOf(cut.Find("[data-testid=summary-score-us]")).Should().Be("US 11 −12");
    cut.FindAll("[data-testid=hand] .playing-card").Should().BeEmpty("the cards left in a hand that stopped early are not played or shown");
  }

  [Fact]
  public void OfferToContinueToPlayersWhoWaitForTheDeal()
  {
    var cut = Open(Scored(dealer: 3));

    cut.Find("[data-testid=next-hand]").TextContent.Trim().Should().Be("CONTINUE", "a player who doesn't deal can't start the next hand");
  }

  [Fact]
  public void OfferTheNextHandToTheDealer()
  {
    var cut = Open(Scored(dealer: 3), Dee);

    cut.Find("[data-testid=next-hand]").TextContent.Trim().Should().Be("NEXT HAND");
  }

  [Fact]
  public void HoldTheDealersNextHandUntilEveryoneHasHadTimeToReadTheSummary()
  {
    var cut = Open(Scored(dealer: 3), Dee);

    cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeTrue("the others are still reading the summary");
    cut.Find("[data-testid=summary-cooldown]").GetAttribute("style").Should().Contain($"--cooldown: {CoolDown.TotalMilliseconds}ms");

    cut.InvokeAsync(() => Clock.Advance(CoolDown - TimeSpan.FromMilliseconds(1)));
    cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeTrue();

    cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMilliseconds(1)));
    cut.WaitForAssertion(() => cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeFalse());
    cut.FindAll("[data-testid=summary-cooldown]").Should().BeEmpty("the bar has run out: the dealer can deal");
  }

  [Fact]
  public void ShowThePlayersWhoWaitWhenTheDealerCanDealAndLetThemContinueAtOnce()
  {
    var cut = Open(Scored(dealer: 3));

    cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeFalse("CONTINUE only closes their own summary");
    cut.Find("[data-testid=summary-cooldown]").TextContent.Should().Contain("Dee");

    cut.InvokeAsync(() => Clock.Advance(CoolDown));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=summary-cooldown]").Should().BeEmpty());
  }

  [Fact]
  public void KeepTheCoolDownOffAGameThatIsOver()
  {
    var cut = Open(Won());

    cut.FindAll("[data-testid=summary-cooldown]").Should().BeEmpty();
  }

  [Fact]
  public void KeepTheReadyToDealChipOffTheFeltWhileTheSummaryIsUp()
  {
    var cut = Open(Scored(dealer: 3));

    cut.FindAll("[data-testid=stage-placeholder]").Should().BeEmpty("it would peek out from behind the summary");
    cut.Find("[data-testid=next-hand]").Click();
    cut.Find("[data-testid=stage-placeholder]").TextContent.Should().Contain("READY TO DEAL");
  }

  [Fact]
  public void CloseOnNextHandForPlayersWhoDontDeal()
  {
    var cut = Open(Scored(dealer: 3));

    cut.Find("[data-testid=next-hand]").Click();

    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
    cut.Find("[data-testid=status]").TextContent.Should().Be("Waiting for Dee to deal");
  }

  [Fact]
  public void LetTheDealerDealTheNextHandFromTheSummary()
  {
    var cut = Open(Scored(dealer: 3), Dee);
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/hands", new DealHandResponse(Code, 10, 3, 0));
    Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS");
    cut.InvokeAsync(() => Clock.Advance(CoolDown));

    cut.Find("[data-testid=next-hand]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Bidding"));
    Api.BodyOf<DealHand>(HttpMethod.Post, $"/api/games/{Code}/hands").Should().Be(new DealHand(new PlayerId(Dee)));
    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheDealButtonToTheDealerBehindTheSummary()
  {
    var cut = Open(Scored(dealer: 3), Dee);
    cut.InvokeAsync(() => Clock.Advance(CoolDown));

    cut.Find("[data-testid=next-hand]").Click();

    cut.Find("[data-testid=deal]").Should().NotBeNull("closing without dealing must not strand the table");
  }

  // Owner decision: the next deal closes the summary on every screen, so a player who has not pressed CONTINUE yet
  // sees the deal play instead of coming back to bidding already under way.
  [Fact]
  public async Task FadeOutWhenTheNextHandIsDealt()
  {
    var cut = Open(Scored(dealer: 3));
    Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS");

    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Bidding"));
    cut.Find("[data-testid=game]").GetAttribute("data-summary").Should().Be("closing");
    cut.Find("[data-testid=hand-summary-scrim]").GetAttribute("data-leave").Should().Be("fade");
    cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeTrue("the summary is on its way out");
    cut.Find("[data-testid=summary-headline]").TextContent.Should().Be("WE MADE IT!", "it fades as it was, nothing replays");
  }

  [Fact]
  public async Task CloseOnceItHasFadedWhenTheNextHandIsDealt()
  {
    var cut = Open(Scored(dealer: 3));
    Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS");
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Bidding"));

    await cut.InvokeAsync(() => Clock.Advance(Quick));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty());
    cut.Find("[data-testid=game]").GetAttribute("data-summary").Should().BeNull();
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post, "only the dealer deals, and only before the deal");
  }

  [Fact]
  public async Task LetTheDealPlayAsTheSummaryCloses()
  {
    var cut = Open(Scored(dealer: 3));
    Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS");

    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().HaveCount(2, "the new hand is dealt in front of the player"));
  }

  [Fact]
  public async Task StayClosedWhenTheDealtHandIsReadAgain()
  {
    var cut = Open(Scored(dealer: 3));
    Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS");
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Bidding"));
    await cut.InvokeAsync(() => Clock.Advance(Quick));

    await cut.InvokeAsync(Hub.PushGameChangedAsync);
    await cut.InvokeAsync(() => Clock.Advance(Quick));

    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
  }

  [Fact]
  public async Task StayOpenWhenTheScoredHandIsReadAgain()
  {
    var cut = Open(Scored(dealer: 3));

    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.Find("[data-testid=summary-headline]").TextContent.Should().Be("WE MADE IT!");
    cut.Find("[data-testid=game]").GetAttribute("data-summary").Should().Be("open");
  }

  [Fact]
  public async Task NotReopenOnceClosedWhenTheScoredHandIsReadAgain()
  {
    var cut = Open(Scored(dealer: 3));
    cut.Find("[data-testid=next-hand]").Click();

    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
    cut.Find("[data-testid=game]").GetAttribute("data-summary").Should().BeNull();
  }

  [Fact]
  public void NotShowASummaryBeforeAnyHandIsScored()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
  }

  [Fact]
  public void CrownTheWinnersOnTheGameWonScreen()
  {
    var cut = Open(Won(Team.NorthSouth));

    cut.FindAll("[data-testid=table]").Should().BeEmpty("the game-won screen replaces the table");
    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
    cut.Find("[data-testid=game-won]").ClassList.Should().Contain("ours");
    cut.Find("[data-testid=won-over]").TextContent.Should().Be("GAME OVER · HAND 10");
    cut.Find("[data-testid=won-headline]").TextContent.Trim().Should().Be("WE WIN!");
    cut.Find("[data-testid=won-team]").TextContent.Should().Be("US · Ana & Cy");
    TextOf(cut.Find("[data-testid=won-score]")).Should().Be("35 TO 24");
    cut.Find("[data-testid=won-last-hand]").TextContent.Should().Be("YOUR HOSS · TOOK ALL 6 · +12");
  }

  /// <summary>The winners' crown is drawn in brass: its stroke is a gradient inside the crown's own drawing.</summary>
  [Fact]
  public void CrownTheWinnersInBrass()
  {
    var cut = Open(Won(Team.NorthSouth));

    var crown = cut.Find("[data-testid=game-won] svg.crown");
    var paint = crown.GetAttribute("stroke") ?? "";
    paint.Should().MatchRegex(@"^url\(#[\w-]+\)$");
    crown.QuerySelector($"defs linearGradient#{paint[5..^1]}").Should().NotBeNull("the gradient is the crown's own");
  }

  [Fact]
  public void TellTheLosersWhoWon()
  {
    var cut = Open(Won(Team.EastWest));

    cut.Find("[data-testid=game-won]").ClassList.Should().Contain("theirs");
    cut.Find("[data-testid=won-headline]").TextContent.Trim().Should().Be("THEY WIN");
    cut.Find("[data-testid=won-team]").TextContent.Should().Be("THEM · Ben & Dee");
    TextOf(cut.Find("[data-testid=won-score]")).Should().Be("18 TO 36", "your team's score comes first, win or lose");
    cut.Find("[data-testid=won-score]").GetAttribute("aria-label").Should().Be("Final score: us 18, them 36");
    cut.Find("[data-testid=won-last-hand]").TextContent.Should().Be("BEN'S HOSS · TOOK ALL 6 · +12");
  }

  [Fact]
  public void HoldTheCoolDownForSevenSeconds() =>
    CoolDown.Should().Be(TimeSpan.FromSeconds(7));

  [Fact]
  public void NotifyTheServerWhenAWaitingPlayerTapsContinue()
  {
    var cut = Open(Scored(dealer: 3));

    cut.Find("[data-testid=next-hand]").Click();

    Hub.SummaryDismisses.Should().ContainSingle(d => d.GameId == Code && d.PlayerId == Ana && d.HandNumber == 9);
  }

  [Fact]
  public async Task UnlockTheHumanDealersNextHandEarlyWhenAllOtherHumansAreReady()
  {
    var cut = Open(Scored(dealer: 3), Dee);
    cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeTrue();

    await cut.InvokeAsync(() => Hub.PushHandSummaryReadyAsync(new SummaryReadyNotice(Code, 9)));

    cut.WaitForAssertion(() => cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeFalse());
    cut.FindAll("[data-testid=summary-cooldown]").Should().BeEmpty();
  }

  [Fact]
  public async Task IgnoreAStaleHandSummaryReadyNotice()
  {
    var cut = Open(Scored(dealer: 3), Dee);
    cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeTrue();

    await cut.InvokeAsync(() => Hub.PushHandSummaryReadyAsync(new SummaryReadyNotice(Code, 8)));

    cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeTrue();
    cut.FindAll("[data-testid=summary-cooldown]").Should().NotBeEmpty();
  }

  [Fact]
  public void GoHomeFromTheGameWonScreen()
  {
    var cut = Open(Won());

    cut.Find("[data-testid=home]").Click();

    Navigation.Uri.Should().Be(Navigation.BaseUri);
  }
}
