using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The idle reminder: while your move waits, hoss-reminder.js counts 15, 30 and 60 s (resetting on any tap or key,
/// pausing while the page is hidden) and calls back; each reminder is the tick-tock vibration and one breath of the
/// status banner, never a sound; each tick firmer than the last (nudge, nudgeagain, nudgelast). What a pattern feels like is hoss-feedback.js's; here: when the reminder runs and what
/// a reminder does to the table.
/// </summary>
public sealed class IdleReminderShould : UiTest
{
  private const int Ana = 1;
  private const string Reminder = "./_content/Hoss.Ui/hoss-reminder.js";
  private const string Feedback = "./_content/Hoss.Ui/hoss-feedback.js";

  private (BunitJSModuleInterop Reminder, BunitJSModuleInterop Feedback) Modules()
  {
    var reminder = JSInterop.SetupModule(Reminder);
    reminder.SetupVoid("remind", _ => true).SetVoidResult();
    reminder.SetupVoid("stop", _ => true).SetVoidResult();
    var feedback = JSInterop.SetupModule(Feedback);
    feedback.SetupVoid("play", _ => true).SetVoidResult();
    feedback.SetupVoid("want", _ => true).SetVoidResult();
    return (reminder, feedback);
  }

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private static Task Nudge(IRenderedComponent<Game> cut, int n) =>
    cut.InvokeAsync(() => cut.FindComponent<IdleReminder>().Instance.Nudged(n));

  [Fact]
  public void RemindAtFifteenThirtyAndSixtySeconds()
  {
    IdleReminder.Schedule.Should().Equal(TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60));
  }

  [Fact]
  public void StartCountingWhenYourMoveArrives()
  {
    var (reminder, _) = Modules();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => reminder.VerifyInvoke("remind").Arguments[1].Should().BeEquivalentTo(new[] { 15000, 30000, 60000 }));
  }

  [Fact]
  public void NotCountWhileTheTableWaitsForSomeoneElse()
  {
    var (reminder, _) = Modules();

    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").ClassList.Should().Contain("waiting"));
    reminder.Invocations.Should().NotContain(i => i.Identifier == "remind");
  }

  [Fact]
  public void NotCountForASpectator()
  {
    var (reminder, _) = Modules();
    Api.Game = AnasTurnToFollowSpades();
    Navigation.NavigateTo($"/games/{Code}/play");

    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    reminder.Invocations.Should().NotContain(i => i.Identifier == "remind");
  }

  [Fact]
  public void BreatheTheBannerOncePerReminder()
  {
    Modules();
    var cut = Open(AnasTurnToFollowSpades());

    Nudge(cut, 1);
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").GetAttribute("data-nudge").Should().Be("1"));
    Nudge(cut, 2);

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").GetAttribute("data-nudge").Should().Be("2"));
  }

  [Fact]
  public void TickTockWithoutASound()
  {
    var (_, feedback) = Modules();
    var cut = Open(AnasTurnToFollowSpades());

    Nudge(cut, 1);

    cut.WaitForAssertion(() => feedback.VerifyInvoke("play"));
    var args = feedback.VerifyInvoke("play").Arguments;
    args[0].Should().BeEquivalentTo(Array.Empty<object>(), "a sound every 15 s would nag the room");
    args[1].Should().BeEquivalentTo(new[] { new { Pattern = "nudge", At = 0 } });
  }

  [Theory]
  [InlineData(1, "nudge")]
  [InlineData(2, "nudgeagain")]
  [InlineData(3, "nudgelast")]
  public void TapHarderEachTimeYourMoveWaitsLonger(int reminder, string pattern)
  {
    var (_, feedback) = Modules();
    var cut = Open(AnasTurnToFollowSpades());

    Nudge(cut, reminder);

    cut.WaitForAssertion(() => feedback.VerifyInvoke("play"));
    var args = feedback.VerifyInvoke("play").Arguments;
    args[0].Should().BeEquivalentTo(Array.Empty<object>(), "still no sound, however long the wait");
    args[1].Should().BeEquivalentTo(new[] { new { Pattern = pattern, At = 0 } });
  }

  [Fact]
  public void OnlyBreatheWithVibrationOff()
  {
    Settings.SetVibration(false);
    var (_, feedback) = Modules();
    var cut = Open(AnasTurnToFollowSpades());

    Nudge(cut, 1);

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").GetAttribute("data-nudge").Should().Be("1"));
    feedback.Invocations.Should().NotContain(i => i.Identifier == "play");
  }

  [Fact]
  public void StopAndClearWhenYourMoveIsMade()
  {
    var (reminder, _) = Modules();
    var cut = Open(AnasTurnToFollowSpades());
    Nudge(cut, 1);
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").GetAttribute("data-nudge").Should().Be("1"));

    Api.Game = Playing(["JH", "JD", "AH", "KS"], current: 1, leader: 1, plays: [(1, "QS"), (2, "9S"), (3, "AS"), (0, "10S")]);
    cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").HasAttribute("data-nudge").Should().BeFalse());
    cut.WaitForAssertion(() => reminder.VerifyInvoke("stop"));
  }

  [Fact]
  public void StartOverForEachNewMove()
  {
    var (reminder, _) = Modules();
    var cut = Open(Dealt(GameStage.Bidding, dealer: 3, current: 0) with { Bids = [] });
    cut.WaitForAssertion(() => reminder.VerifyInvoke("remind"));
    Nudge(cut, 1);

    // Ana bid 4 and won the bid at once (everyone else passed): naming trump is her next move.
    Api.Game = Dealt(GameStage.SelectingTrump, dealer: 3, current: 0) with { WinningBid = new BidView(1, 0, Bid.Four), Bids = [new(1, 0, Bid.Four)] };
    cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => reminder.Invocations["remind"].Count.Should().Be(2, "each move gets its own three"));
    cut.Find("[data-testid=status]").HasAttribute("data-nudge").Should().BeFalse();
  }

  [Fact]
  public void NameEachMoveByTheTableItWaitsOn()
  {
    var bidding = TableView.For(Dealt(GameStage.Bidding, dealer: 3, current: 0), Ana);
    var trump = TableView.For(Dealt(GameStage.SelectingTrump, dealer: 3, current: 0) with { WinningBid = new BidView(1, 0, Bid.Four) }, Ana);

    IdleReminder.MoveOf(bidding).Should().NotBeNull().And.NotBe(IdleReminder.MoveOf(trump));
    IdleReminder.MoveOf(TableView.For(AnasTurnToFollowSpades() with { CurrentSeat = 1 }, Ana)).Should().BeNull();
    IdleReminder.MoveOf(null).Should().BeNull();
  }
}
