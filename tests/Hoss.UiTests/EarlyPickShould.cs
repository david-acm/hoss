using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.PlayCard;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// Choosing a card before your turn (owner, Dec 26): as soon as a trick is led the cards that won't follow are grayed out,
/// and a card can be chosen while the table waits on someone else. It never plays itself and nobody is told of it: it is
/// played on your turn, by your tap. The viewer is Ana (player 1, seat 0), holding J♥ J♦ A♥ K♠ 10♠ with hearts trump.
/// </summary>
public sealed class EarlyPickShould : UiTest
{
  private const int Ana = 1;

  private static readonly string[] Hand = ["JH", "JD", "AH", "KS", "10S"];

  private static readonly string PlayCardPath = $"/api/games/{Code}/players/{Ana}/cards";

  /// <summary>Ben led Q♠ and Cy is to play: Ana is last but one, and must follow with K♠ or 10♠.</summary>
  private static GameResponse SpadesLed(long version = 10) =>
    Playing(Hand, current: 2, leader: 1, plays: [(1, "QS")]) with { Version = version };

  /// <summary>Ben won the last trick and has not led yet: nothing is ruled out.</summary>
  private static GameResponse BeforeTheLead(long version = 9) => Playing(Hand, current: 1, leader: 1, plays: []) with { Version = version };

  private static GameResponse AnasTurn(long version = 12) => AnasTurnToFollowSpades() with { Version = version };

  private IRenderedComponent<Game> Open(GameResponse game, int? playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play{(playerId is { } id ? $"?playerId={id}" : "")}");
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

  private static string[] Grayed(IRenderedComponent<Game> cut) =>
    [.. cut.FindAll("[data-testid=hand] .state-unplayable, [data-testid=hand] .state-locked").Select(c => c.GetAttribute("data-testid")!)];

  private static string[] Chosen(IRenderedComponent<Game> cut) =>
    [.. cut.FindAll("[data-testid=hand] .state-selected").Select(c => c.GetAttribute("data-testid")!)];

  private int Commands => Api.Requests.Count(r => r.Method == HttpMethod.Post && r.PathAndQuery.StartsWith("/api/games", StringComparison.Ordinal));

  [Fact]
  public async Task GrayOutTheCardsThatWontFollowAsSoonAsTheTrickIsLed()
  {
    var cut = Open(BeforeTheLead());
    Grayed(cut).Should().BeEmpty("nothing is ruled out before a card is led");

    await ChangeAsync(cut, SpadesLed());

    cut.WaitForAssertion(() => Grayed(cut).Should().Equal("card-JH", "card-JD", "card-AH"));
    cut.Find("[data-testid=status]").TextContent.Should().Be("Waiting for Cy to play");
  }

  [Fact]
  public void LockThemInGuidedModeAsOnYourTurn()
  {
    Settings.SetGuided(true);

    var cut = Open(SpadesLed());

    cut.FindAll("[data-testid=hand] .state-locked").Should().HaveCount(3);
  }

  [Fact]
  public void ChooseACardWhileSomeoneElseIsToPlayAndTellNobody()
  {
    var cut = Open(SpadesLed());

    cut.Find("[data-testid=card-KS]").Click();

    Chosen(cut).Should().Equal("card-KS");
    cut.Find("[data-testid=play]").TextContent.Trim().Should().Be("PLAY K♠︎");
    cut.Find("[data-testid=play]").HasAttribute("disabled").Should().BeTrue("it can only be played on your turn");
    Commands.Should().Be(0);
    Hub.Reactions.Should().BeEmpty();
  }

  [Fact]
  public void SwitchToAnotherCardOrLetItGo()
  {
    var cut = Open(SpadesLed());

    cut.Find("[data-testid=card-KS]").Click();
    cut.Find("[data-testid=card-10S]").Click();
    Chosen(cut).Should().Equal("card-10S");

    cut.Find("[data-testid=card-10S]").Click();
    Chosen(cut).Should().BeEmpty();
    Commands.Should().Be(0);
  }

  [Fact]
  public async Task KeepTheChoiceForYourTurnWithoutPlayingIt()
  {
    var cut = Open(SpadesLed());
    cut.Find("[data-testid=card-KS]").Click();

    await ChangeAsync(cut, AnasTurn());
    Clock.Advance(TimeSpan.FromMinutes(5));

    cut.WaitForAssertion(() => cut.Find("[data-testid=play]").HasAttribute("disabled").Should().BeFalse());
    Chosen(cut).Should().Equal("card-KS");
    Commands.Should().Be(0, "a card never plays itself");
  }

  [Fact]
  public async Task PlayTheChoiceWithOneTapOnPlayAsSoonAsYourTurnComes()
  {
    Api.Reply(HttpMethod.Post, PlayCardPath, new PlayCardResponse(Code, Ana, Card.Parse("KS"), GameStage.Playing, 1, 3, null, 18, 24, null));
    var cut = Open(SpadesLed());
    cut.Find("[data-testid=card-KS]").Click();
    await ChangeAsync(cut, AnasTurn());

    cut.WaitForAssertion(() => cut.Find("[data-testid=play]:not([disabled])"));
    cut.Find("[data-testid=play]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<CardRequest>(HttpMethod.Post, PlayCardPath)!.Card.Should().Be(Card.Parse("KS")));
  }

  [Fact]
  public async Task PlayTheChoiceWithOneTapOnTheCardOnceYourTurnHasSettled()
  {
    Api.Reply(HttpMethod.Post, PlayCardPath, new PlayCardResponse(Code, Ana, Card.Parse("KS"), GameStage.Playing, 1, 3, null, 18, 24, null));
    var cut = Open(SpadesLed());
    cut.Find("[data-testid=card-KS]").Click();
    await ChangeAsync(cut, AnasTurn());
    cut.WaitForAssertion(() => cut.Find("[data-testid=play]:not([disabled])"));
    Clock.Advance(TimeSpan.FromMilliseconds(500));

    cut.Find("[data-testid=card-KS]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<CardRequest>(HttpMethod.Post, PlayCardPath)!.Card.Should().Be(Card.Parse("KS")));
  }

  [Fact]
  public async Task AskForAnotherTapWhenTheFirstLandsJustAsYourTurnStarts()
  {
    // Ana taps K♠ to let it go; Dee's card gets here first and it is Ana's turn when the tap is read. It neither plays the
    // card nor undoes her choice: the card says what the next tap will do.
    Api.Reply(HttpMethod.Post, PlayCardPath, new PlayCardResponse(Code, Ana, Card.Parse("KS"), GameStage.Playing, 1, 3, null, 18, 24, null));
    var cut = Open(SpadesLed());
    cut.Find("[data-testid=card-KS]").Click();
    await ChangeAsync(cut, AnasTurn());
    cut.WaitForAssertion(() => cut.Find("[data-testid=play]:not([disabled])"));

    foreach (var _ in new[] { 1, 2 })   // however often it is tapped in that half second
    {
      Clock.Advance(TimeSpan.FromMilliseconds(200));
      cut.Find("[data-testid=card-KS]").Click();
      Chosen(cut).Should().Equal("card-KS");
      cut.Find("[data-testid=card-KS] [data-testid=card-hint]").TextContent.Should().Be("Tap again");
      Commands.Should().Be(0, "a tap meant for the moment before never plays a card");
    }

    Clock.Advance(TimeSpan.FromMilliseconds(100));
    cut.Find("[data-testid=card-KS]").Click();
    cut.WaitForAssertion(() => Api.BodyOf<CardRequest>(HttpMethod.Post, PlayCardPath)!.Card.Should().Be(Card.Parse("KS")));
  }

  [Fact]
  public async Task StopAskingForAnotherTapOnceAnotherCardIsChosen()
  {
    var cut = Open(SpadesLed());
    cut.Find("[data-testid=card-KS]").Click();
    await ChangeAsync(cut, AnasTurn());
    cut.WaitForAssertion(() => cut.Find("[data-testid=play]:not([disabled])"));
    cut.Find("[data-testid=card-KS]").Click();
    cut.Find("[data-testid=card-hint]");

    cut.Find("[data-testid=card-10S]").Click();

    Chosen(cut).Should().Equal("card-10S");
    cut.FindAll("[data-testid=card-hint]").Should().BeEmpty();
  }

  [Fact]
  public async Task PlayACardChosenOnYourTurnWithASecondTapAtOnce()
  {
    Api.Reply(HttpMethod.Post, PlayCardPath, new PlayCardResponse(Code, Ana, Card.Parse("KS"), GameStage.Playing, 1, 3, null, 18, 24, null));
    var cut = Open(SpadesLed());
    await ChangeAsync(cut, AnasTurn());
    cut.WaitForAssertion(() => cut.Find("[data-testid=hand].active"));

    cut.Find("[data-testid=card-KS]").Click();
    cut.Find("[data-testid=card-KS]").Click();

    cut.WaitForAssertion(() => Commands.Should().Be(1, "both taps were made on Ana's turn"));
  }

  [Fact]
  public async Task DropTheChoiceForGoodWhenTheSuitLedRulesItOut()
  {
    var cut = Open(BeforeTheLead());
    cut.Find("[data-testid=card-AH]").Click();
    Chosen(cut).Should().Equal("card-AH");

    await ChangeAsync(cut, SpadesLed());

    cut.WaitForAssertion(() => Chosen(cut).Should().BeEmpty());
    cut.Find("[data-testid=card-AH] [data-testid=card-hint]").TextContent.Should().Be("Follow ♠︎");
    cut.Find("[data-testid=play]").TextContent.Trim().Should().Be("PLAY");

    // The next trick rules nothing out: the dropped card does not come back by itself.
    await ChangeAsync(cut, BeforeTheLead(version: 20));
    cut.WaitForAssertion(() => Grayed(cut).Should().BeEmpty());
    Chosen(cut).Should().BeEmpty();
  }

  [Fact]
  public async Task KeepTheChoiceWhenTheSuitLedAllowsIt()
  {
    var cut = Open(BeforeTheLead());
    cut.Find("[data-testid=card-KS]").Click();

    await ChangeAsync(cut, SpadesLed());

    cut.WaitForAssertion(() => Grayed(cut).Should().HaveCount(3));
    Chosen(cut).Should().Equal("card-KS");
  }

  [Fact]
  public void ChooseTheNextCardOnceYouHavePlayedToTheTrick()
  {
    var cut = Open(Playing(["JH", "JD", "AH", "10S"], current: 1, leader: 0, plays: [(0, "KS")]));

    Grayed(cut).Should().BeEmpty("the next trick's suit is not known yet");
    cut.Find("[data-testid=card-AH]").Click();

    Chosen(cut).Should().Equal("card-AH");
  }

  [Fact]
  public async Task ForgetTheChoiceWhenTheHandEnds()
  {
    var cut = Open(SpadesLed());
    cut.Find("[data-testid=card-KS]").Click();

    await ChangeAsync(cut, Scored() with { Version = 13 });
    await ChangeAsync(cut, SpadesLed(version: 30) with { HandNumber = 10 });

    cut.WaitForAssertion(() => cut.Find("[data-testid=card-KS]"));
    Chosen(cut).Should().BeEmpty("K♠ in the next hand is not the K♠ chosen in this one");
  }

  [Fact]
  public void OfferNothingToThePartnerWhoSitsOut()
  {
    var game = Playing(Hand, current: 1, leader: 2, plays: [(2, "QS")]) with { LoneSeat = 2, SittingOut = 0 };

    var cut = Open(game);

    cut.FindAll("[data-testid=hand] button").Should().BeEmpty();
    Grayed(cut).Should().BeEmpty();
  }

  [Fact]
  public void OfferNothingToASpectator()
  {
    TableView.For(SpadesLed() with { Hand = [], NextPlays = [] }, playerId: null).MayChooseEarly.Should().BeFalse();
  }

  [Fact]
  public void OfferNothingOutsideTheTricks()
  {
    TableView.For(Dealt(GameStage.Bidding, dealer: 3, current: 1, Hand), Ana).MayChooseEarly.Should().BeFalse();
    TableView.For(Dealt(GameStage.SelectingTrump, dealer: 3, current: 1, Hand), Ana).MayChooseEarly.Should().BeFalse();
    TableView.For(AnasTurn(), Ana).MayChooseEarly.Should().BeFalse("it is her turn");
  }

  [Fact]
  public void GrayOutExactlyWhatTheServerSaysWontFollow()
  {
    // docs/decisions/0010-server-sends-results.md: by the rule K♠ and 10♠ would follow; the server says only 10♠.
    TableView.For(SpadesLed() with { NextPlays = Cards("10S") }, Ana).Choosable.Should().BeEquivalentTo(Cards("10S"));
  }

  [Fact]
  public async Task GrayOutAndChooseWhenPushesAreApplied()
  {
    Flags.Set(new Dictionary<string, bool> { [Hoss.Features.GetFeatures.HossFeatures.PushPayload] = true });
    var cut = Open(BeforeTheLead());
    cut.Find("[data-testid=card-KS]").Click();
    Api.Game = SpadesLed();

    await cut.InvokeAsync(() => Hub.PushGameChangedAsync(SpadesLed() with { Hand = [], LegalPlays = [], NextPlays = [] }));

    cut.WaitForAssertion(() => Grayed(cut).Should().HaveCount(3));
    Chosen(cut).Should().Equal("card-KS");
  }
}
