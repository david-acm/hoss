using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The App Store rating prompt (#303): Apple's own "Enjoying Hoss?" stars, asked for by the iOS app at a happy moment.
/// <see cref="ReviewAsk"/> decides when: the <c>RatingPrompt</c> flag is on, this device finished at least 2 games, it
/// was not asked in the last 30 days (a device-local date), and only on the game-won screen after a won game (once its
/// celebration is over) or while the summary of a hand this player's team made a Hoss bid on is open. Never mid-hand,
/// never after a loss, never on the first game. The web host passes no review hook, so it never asks.
/// </summary>
public sealed class ReviewAskShould : UiTest
{
  private const int Ana = 1, Ben = 2;
  private const string Module = "./_content/Hoss.Ui/hoss-celebrate.js";

  private static readonly TimeSpan TrickGone = CardMotion.For(HossThemes.All[0].Palette).LastTakenTrick;

  private int _asked;

  /// <summary>The iOS app: a host that passes its rating prompt.</summary>
  private Func<Task>? _review;

  private Task Reviewed()
  {
    _asked++;
    return Task.CompletedTask;
  }

  /// <summary>The iOS app: a host that passes its rating prompt.</summary>
  private void HostReview() => _review = Reviewed;

  /// <summary>The iOS app, for the table: the page's own ReviewAsk asks through this hook.</summary>
  private void HostReviewOnTheTable()
  {
    HostReview();
    ReviewHookForTests.Show = Reviewed;
  }

  private void RatingPromptOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.RatingPrompt] = true });

  private void Stored(int finished, string? asked = null) =>
    JSInterop.Setup<string?>("localStorage.getItem", ReviewAsk.StorageKey)
      .SetResult(JsonSerializer.Serialize(new { Finished = finished, Asked = asked }, JsonSerializerOptions.Web));

  private IReadOnlyList<string> Writes() =>
    [.. JSInterop.Invocations["localStorage.setItem"].Where(i => (string?)i.Arguments[0] == ReviewAsk.StorageKey).Select(i => (string)i.Arguments[1]!)];

  private IReadOnlyList<string?> Usage() => [.. Api.Usage.Select(u => u.Event)];

  private ReviewAsk? _ask;

  private ReviewAsk Ask => _ask ??= new(new ReviewHook(_review), ((IServiceProvider)Services).GetRequiredService<IJSRuntime>(), Clock, Flags, VisitUsage);

  private IRenderedComponent<Game> Open(GameResponse game, int? playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}/play?playerId={id}" : $"/games/{Code}/play");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]"));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  /// <summary>The celebration module; <paramref name="finish"/> false leaves each celebration playing until the test ends it.</summary>
  private void SetupCelebrate(bool finish)
  {
    var module = JSInterop.SetupModule(Module);
    _play = module.SetupVoid("play", _ => true);
    if (finish)
      _play.SetVoidResult();
  }

  private dynamic? _play;

  /// <summary>Ana went Hoss and made it, hand 9, the game goes on.</summary>
  private static GameResponse OurHossMade() =>
    Scored(bidder: 0, bid: Bid.Hoss, taken: 6, points: 12, lone: 0, northSouth: 30, eastWest: 24);

  /// <summary>The same hand, ended in front of the players: the last trick is still going to Ana.</summary>
  private static GameResponse OurHossMadeOnTheLastTrick() => OurHossMade() with
  {
    LastTrick = new TrickView(1, [new(1, Card.Parse("KC")), new(3, Card.Parse("10C")), new(0, Card.Parse("AC"))], WonBy: 0),
  };

  // ---- the service ----

  [Fact]
  public void BeOffByDefault()
  {
    HossFeatures.Defaults[HossFeatures.RatingPrompt].Should().BeFalse();
    new FeatureFlags().IsOn(HossFeatures.RatingPrompt).Should().BeFalse();
  }

  [Fact]
  public void ComeAfterTheEventsBeforeIt()
  {
    var names = Enum.GetNames<Hoss.Features.Usage.UsageEvent>();
    Array.IndexOf(names, "RatingAsked").Should().Be(Array.IndexOf(names, "TipThanked") + 1, "it was appended, never inserted");
  }

  [Fact]
  public void HaveNoReviewHookOnTheWeb()
  {
    var services = new ServiceCollection();
    services.AddHossUi();
    services.AddSingleton<IJSRuntime>(JSInterop.JSRuntime);

    using var provider = services.BuildServiceProvider();
    using var scope = provider.CreateScope();
    var hook = scope.ServiceProvider.GetService<ReviewHook>();

    (hook?.Show).Should().BeNull("the web passes no review hook, so the UI never asks there");
  }

  [Fact]
  public void HaveTheReviewHookAHostPasses()
  {
    var services = new ServiceCollection();
    services.AddHossUi(review: () => Task.CompletedTask);
    services.AddSingleton<IJSRuntime>(JSInterop.JSRuntime);

    using var provider = services.BuildServiceProvider();
    using var scope = provider.CreateScope();

    scope.ServiceProvider.GetRequiredService<ReviewHook>().Show.Should().NotBeNull();
  }

  [Fact]
  public async Task NotAskWithoutAReviewHook()
  {
    RatingPromptOn();
    Stored(finished: 5);

    (await Ask.AfterWonGameAsync()).Should().BeFalse();
    (await Ask.AfterMadeHossAsync()).Should().BeFalse();

    Writes().Should().BeEmpty();
    Usage().Should().NotContain("RatingAsked");
  }

  [Fact]
  public async Task NotAskWhileTheFlagIsOff()
  {
    HostReview();
    Stored(finished: 5);

    (await Ask.AfterWonGameAsync()).Should().BeFalse();
    (await Ask.AfterMadeHossAsync()).Should().BeFalse();
    await Ask.GameFinishedAsync(Code);

    _asked.Should().Be(0);
    JSInterop.Invocations.Should().NotContain(i => (i.Identifier == "localStorage.getItem" || i.Identifier == "localStorage.setItem")
      && (string?)i.Arguments[0] == ReviewAsk.StorageKey, "with the flag off nothing is read or written");
  }

  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  public async Task NotAskBeforeTwoGamesAreFinishedOnThisDevice(int finished)
  {
    HostReview();
    RatingPromptOn();
    Stored(finished);

    (await Ask.AfterWonGameAsync()).Should().BeFalse();
    (await Ask.AfterMadeHossAsync()).Should().BeFalse();

    _asked.Should().Be(0);
  }

  [Fact]
  public async Task AskAfterAWonGameOnceTwoGamesAreFinished()
  {
    HostReview();
    RatingPromptOn();
    Stored(finished: 2);

    (await Ask.AfterWonGameAsync()).Should().BeTrue();

    _asked.Should().Be(1);
    Writes().Should().ContainSingle().Which.Should().Contain(Clock.GetLocalNow().ToString("yyyy-MM-dd"));
    Usage().Should().ContainSingle(e => e == "RatingAsked");
  }

  [Fact]
  public async Task AskAfterAMadeHossOnceTwoGamesAreFinished()
  {
    HostReview();
    RatingPromptOn();
    Stored(finished: 3);

    (await Ask.AfterMadeHossAsync()).Should().BeTrue();

    _asked.Should().Be(1);
    Usage().Should().ContainSingle(e => e == "RatingAsked");
  }

  [Fact]
  public async Task NotAskAgainWithinThirtyDays()
  {
    HostReview();
    RatingPromptOn();
    var today = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
    Stored(finished: 4, asked: today.AddDays(-29).ToString("yyyy-MM-dd"));

    (await Ask.AfterWonGameAsync()).Should().BeFalse();

    Clock.Advance(TimeSpan.FromDays(1));
    Stored(finished: 4, asked: today.AddDays(-29).ToString("yyyy-MM-dd"));
    (await Ask.AfterMadeHossAsync()).Should().BeTrue("30 days have passed");

    _asked.Should().Be(1);
  }

  [Fact]
  public async Task CountEachFinishedGameOnce()
  {
    HostReview();
    RatingPromptOn();
    Stored(finished: 0);

    await Ask.GameFinishedAsync(Code);
    await Ask.GameFinishedAsync(Code);

    Writes().Should().ContainSingle().Which.Should().Contain("\"finished\":1");
  }

  [Fact]
  public async Task NotAskWhenStorageCannotBeRead()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    JSInterop.Setup<string?>("localStorage.getItem", ReviewAsk.StorageKey).SetException(new JSException("no storage"));

    (await Ask.AfterWonGameAsync()).Should().BeFalse();
    _asked.Should().Be(0);
  }

  // ---- the table ----

  [Fact]
  public async Task AskOnTheGameWonScreenOnceTheCelebrationIsOver()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 1);
    SetupCelebrate(finish: false);
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Won());
    cut.WaitForElement("[data-testid=game-won] [data-testid=game-celebration]");
    _asked.Should().Be(0, "the celebration is still playing");

    await cut.InvokeAsync(() => _play!.SetVoidResult());

    cut.WaitForAssertion(() => _asked.Should().Be(1));
  }

  [Fact]
  public async Task AskOnTheGameWonScreenOfTheSecondWonGame()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 1);
    SetupCelebrate(finish: true);

    var cut = Open(Won());

    cut.WaitForElement("[data-testid=game-won]");
    cut.WaitForAssertion(() => _asked.Should().Be(1, "this finished game is the second on this device"));
    Usage().Should().Contain("RatingAsked");
  }

  [Fact]
  public async Task NotAskAfterTheFirstGame()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 0);
    SetupCelebrate(finish: true);

    var cut = Open(Won());

    cut.WaitForElement("[data-testid=game-won]");
    cut.WaitForAssertion(() => Writes().Should().ContainSingle().Which.Should().Contain("\"finished\":1"));
    _asked.Should().Be(0);
  }

  [Fact]
  public async Task NotAskAfterALostGame()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 3);
    SetupCelebrate(finish: true);

    var cut = Open(Won(Team.EastWest));

    cut.WaitForElement("[data-testid=game-won]");
    cut.WaitForAssertion(() => Writes().Should().NotBeEmpty("a lost game still counts as finished"));
    _asked.Should().Be(0);
  }

  [Fact]
  public async Task NotAskAWatcherOfAWonGame()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 3);
    SetupCelebrate(finish: true);

    var cut = Open(Won(), playerId: null);

    cut.WaitForElement("[data-testid=game-won]");
    _asked.Should().Be(0);
    Writes().Should().BeEmpty("a watcher did not play the game");
  }

  [Fact]
  public async Task AskWhileTheSummaryOfOurMadeHossIsOpen()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 2);
    SetupCelebrate(finish: true);

    var cut = Open(OurHossMade());

    cut.WaitForElement("[data-testid=hand-summary]");
    cut.WaitForAssertion(() => _asked.Should().Be(1));
  }

  [Fact]
  public async Task NotAskWhileTheLastTrickOrTheCelebrationIsStillOnTheFelt()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 2);
    SetupCelebrate(finish: false);
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, OurHossMadeOnTheLastTrick());
    _asked.Should().Be(0, "the hand's last trick is still on the felt");
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));
    cut.WaitForElement("[data-testid=table] [data-testid=celebration]");
    _asked.Should().Be(0, "the big win's celebration is still playing");

    await cut.InvokeAsync(() => _play!.SetVoidResult());

    cut.WaitForElement("[data-testid=hand-summary]");
    cut.WaitForAssertion(() => _asked.Should().Be(1, "the summary is open once the celebration is over"));
  }

  [Fact]
  public async Task NotAskMidHand()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 2);

    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Playing");
    _asked.Should().Be(0);
  }

  [Fact]
  public async Task NotAskWhenTheirHossWasMade()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 2);
    SetupCelebrate(finish: true);

    var cut = Open(Scored(bidder: 1, bid: Bid.Hoss, taken: 6, points: 12, lone: 1, northSouth: 18, eastWest: 36));

    cut.WaitForElement("[data-testid=hand-summary]");
    _asked.Should().Be(0);
  }

  [Fact]
  public async Task NotAskWhenOurHossWasSet()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 2);
    SetupCelebrate(finish: true);

    var cut = Open(Scored(bidder: 0, bid: Bid.Hoss, taken: 3, points: -12, lone: 0, northSouth: 6, eastWest: 24));

    cut.WaitForElement("[data-testid=hand-summary]");
    _asked.Should().Be(0);
  }

  [Fact]
  public async Task NotAskAfterAnOrdinaryMadeBid()
  {
    HostReviewOnTheTable();
    RatingPromptOn();
    Stored(finished: 2);
    SetupCelebrate(finish: true);

    var cut = Open(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5));

    cut.WaitForElement("[data-testid=hand-summary]");
    _asked.Should().Be(0);
  }

  [Fact]
  public async Task NotAskOnTheWebWhereNoHostPassesAReviewHook()
  {
    RatingPromptOn();
    Stored(finished: 3);
    SetupCelebrate(finish: true);

    var cut = Open(Won());

    cut.WaitForElement("[data-testid=game-won]");
    Usage().Should().NotContain("RatingAsked");
    Writes().Should().BeEmpty();
  }

  [Fact]
  public async Task NotAskOnTheTableWhileTheFlagIsOff()
  {
    HostReviewOnTheTable();
    Stored(finished: 3);
    SetupCelebrate(finish: true);

    var cut = Open(Won());

    cut.WaitForElement("[data-testid=game-won]");
    _asked.Should().Be(0);
  }

  [Fact]
  public async Task StartOverWhenTheStoredRecordNoLongerParses()
  {
    HostReview();
    RatingPromptOn();
    JSInterop.Setup<string?>("localStorage.getItem", ReviewAsk.StorageKey).SetResult("{not json");

    await Ask.GameFinishedAsync(Code);

    Writes().Should().ContainSingle().Which.Should().Contain("\"finished\":1");
    (await Ask.AfterWonGameAsync()).Should().BeFalse("only one game is finished");
  }

  [Fact]
  public async Task CountFromNothingWhenNothingIsStored()
  {
    HostReview();
    RatingPromptOn();

    await Ask.GameFinishedAsync(Code);

    Writes().Should().ContainSingle().Which.Should().Contain("\"finished\":1");
  }

  [Fact]
  public async Task NotAskWhenTheAskCannotBeKept()
  {
    HostReview();
    RatingPromptOn();
    Stored(finished: 3);
    JSInterop.SetupVoid("localStorage.setItem", i => Equals(i.Arguments[0], ReviewAsk.StorageKey)).SetException(new JSException("full"));

    (await Ask.AfterWonGameAsync()).Should().BeFalse("an ask that can't be remembered could repeat");

    _asked.Should().Be(0);
    Usage().Should().NotContain("RatingAsked");
  }

  [Fact]
  public async Task StillReportTheAskWhenTheHostCannotShowThePrompt()
  {
    _review = () => throw new InvalidOperationException("no scene");
    RatingPromptOn();
    Stored(finished: 3);

    (await Ask.AfterWonGameAsync()).Should().BeTrue();

    Usage().Should().ContainSingle(e => e == "RatingAsked");
  }

  [Fact]
  public async Task AskAgainWhenTheStoredDateIsNotADate()
  {
    HostReview();
    RatingPromptOn();
    Stored(finished: 3, asked: "someday");

    (await Ask.AfterMadeHossAsync()).Should().BeTrue();
  }
}
