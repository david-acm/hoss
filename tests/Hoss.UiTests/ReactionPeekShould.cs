using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Features.QuickReactions;
using Microsoft.JSInterop;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// Quick reactions' one-time peek (QuickReactions flag): early in the first game on this device where you can react,
/// at a calm moment (a trick collected, the table waiting on another seat), the fan opens a little by itself with a few
/// reactions and tucks back into your badge. Remembered in localStorage (hoss-reaction-hint), so once per device. Ana
/// sits at seat 0; the clock only moves when a test moves it.
/// </summary>
public sealed class ReactionPeekShould : UiTest
{
  private const int Ana = 1;

  private static GameResponse WaitingOnBen() => Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 1, leader: 1, plays: []);

  private IRenderedComponent<Game> Open(GameResponse game, bool reactions = true)
  {
    if (reactions)
      Flags.Set(new Dictionary<string, bool> { [HossFeatures.QuickReactions] = true });
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]"));
    return cut;
  }

  private void SeenOnThisDevice() =>
    JSInterop.Setup<string?>("localStorage.getItem", ReactionHintMemory.StorageKey).SetResult("shown");

  private bool Remembered() =>
    JSInterop.Invocations["localStorage.setItem"].Any(i => Equals(i.Arguments[0], ReactionHintMemory.StorageKey));

  [Fact]
  public void PeekTheFanWithThreeReactionsAtACalmMoment()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));
    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty("it waits a few seconds into the calm");

    Clock.Advance(ReactionHint.Wait);

    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));
    var peek = cut.Find("[data-testid=reaction-peek]");
    peek.GetAttribute("aria-hidden").Should().Be("true");
    peek.QuerySelectorAll(".quick").Should().HaveCount(ReactionHint.Chips);
    peek.QuerySelectorAll("button").Should().BeEmpty("the peek is a glimpse, not a menu");
    cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("now");
    cut.Find("[data-testid=my-badge]").ClassList.Should().Contain("peek");
    cut.FindAll("[data-testid=reaction-fan]").Should().BeEmpty();
  }

  [Fact]
  public void TuckTheFanBackAfterItsHold()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));
    Clock.Advance(ReactionHint.Wait);
    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));

    Clock.Advance(ReactionHint.Hold);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty());
    cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("seen");
    cut.Find("[data-testid=my-badge]").ClassList.Should().NotContain("peek");
  }

  [Fact]
  public void RememberOnThisDeviceThatItPeeked()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));
    Remembered().Should().BeFalse();

    Clock.Advance(ReactionHint.Wait);

    cut.WaitForAssertion(() => Remembered().Should().BeTrue());
  }

  [Fact]
  public void NeverPeekAgainOnADeviceThatHasSeenIt()
  {
    SeenOnThisDevice();
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("seen"));

    Clock.Advance(ReactionHint.Wait + ReactionHint.Hold);

    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty();
    Remembered().Should().BeFalse();
  }

  [Fact]
  public void NeverPeekOnYourMove()
  {
    var cut = Open(AnasTurnToFollowSpades());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));

    Clock.Advance(ReactionHint.Wait + ReactionHint.Hold);

    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty();
    cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due", "it waits for a calm moment");
  }

  [Fact]
  public async Task CallItOffWhenYourMoveComesDuringTheWait()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));

    Api.Game = AnasTurnToFollowSpades();
    await cut.InvokeAsync(() => Session.RefreshAsync());
    Clock.Advance(ReactionHint.Wait);

    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty();
    Remembered().Should().BeFalse();
  }

  [Fact]
  public async Task WaitAnewOnceTheInfoSheetIsClosed()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));

    var almost = ReactionHint.Wait - TimeSpan.FromMilliseconds(100);
    Clock.Advance(almost);
    cut.Find("[data-testid=last-trick]").Click();
    cut.Find("[data-testid=last-trick]").Click();
    // The sheet called the first wait off, so closing it starts a whole new one.
    await Clock.TimerDueAt(Clock.GetUtcNow() + ReactionHint.Wait).WaitAsync(TimeSpan.FromSeconds(5));

    Clock.Advance(almost);
    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty("the table has not been calm for long enough since");
    Remembered().Should().BeFalse();

    Clock.Advance(ReactionHint.Wait - almost);
    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));
  }

  [Fact]
  public void TuckBackAtOnceWhenTheInfoSheetOpensDuringThePeek()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));
    Clock.Advance(ReactionHint.Wait);
    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));

    cut.Find("[data-testid=last-trick]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty());
    cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("seen");
  }

  [Fact]
  public void NeverPeekBeforeTheFirstTrickIsCollected()
  {
    var cut = Open(WaitingOnBen() with { LastTrick = null, TricksTaken = new TricksView(0, 0) });
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));

    Clock.Advance(ReactionHint.Wait + ReactionHint.Hold);

    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty();
  }

  [Fact]
  public void NeverPeekWithQuickReactionsOff()
  {
    var cut = Open(WaitingOnBen(), reactions: false);

    Clock.Advance(ReactionHint.Wait + ReactionHint.Hold);

    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty();
    cut.Find("[data-testid=my-badge]").HasAttribute("data-peek").Should().BeFalse();
  }

  [Fact]
  public void OpenTheWholeFanOnATapDuringThePeek()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));
    Clock.Advance(ReactionHint.Wait);
    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));

    cut.Find("[data-testid=reaction-peek]").Click();

    // The tap's render may land after the one the page was drawing (its after-render work talks to the browser).
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=reaction-fan] button").Should().HaveCount(QuickReactions.All.Count));
    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty();
    Hub.Reactions.Should().BeEmpty("a tap on the peek says nothing");
  }

  [Fact]
  public void OpenTheWholeFanWhenTheBadgeIsTappedDuringThePeek()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));
    Clock.Advance(ReactionHint.Wait);
    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));

    cut.Find("[data-testid=my-badge]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=reaction-fan] button").Should().HaveCount(QuickReactions.All.Count));
    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty();
  }

  [Fact]
  public async Task TuckBackAtOnceWhenYourMoveComesDuringThePeek()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));
    Clock.Advance(ReactionHint.Wait);
    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));

    Api.Game = AnasTurnToFollowSpades();
    await cut.InvokeAsync(() => Session.RefreshAsync());

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty());
    cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("seen");
  }

  [Fact]
  public async Task WaitOnceMoreWhileAShoutIsUp()
  {
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));
    var almost = ReactionHint.Wait - TimeSpan.FromMilliseconds(100);
    Clock.Advance(almost);
    await cut.InvokeAsync(() => Hub.PushReactedAsync(new ReactionSent(Code, 1, QuickReactions.Nice, null)));
    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction]"));

    Clock.Advance(ReactionHint.Wait - almost);
    // The wait ran out with Ben's shout up, so the page waits once more. It decides that off the timer's continuation, on
    // its own time: the clock moves past the shout only once the new wait is set, or the first try found the shout gone,
    // peeked, and the full wait below ran its peek out before it was looked for (#254).
    await Clock.TimerDueAt(Clock.GetUtcNow() + ReactionHint.Wait).WaitAsync(TimeSpan.FromSeconds(5));
    cut.FindAll("[data-testid=reaction-peek]").Should().BeEmpty("Ben's shout is up");

    Clock.Advance(ReactionStage.Hold + ReactionStage.Fade);
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=reaction]").Should().BeEmpty());
    Clock.Advance(ReactionHint.Wait);

    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));
  }

  [Fact]
  public void NeverPeekWhenThisDeviceCannotRemember()
  {
    JSInterop.Setup<string?>("localStorage.getItem", ReactionHintMemory.StorageKey).SetException(new JSException("no storage"));
    var cut = Open(WaitingOnBen());

    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("seen"));
  }

  [Fact]
  public void StillPeekWhenTheDeviceCannotWriteItDown()
  {
    JSInterop.SetupVoid("localStorage.setItem", i => Equals(i.Arguments[0], ReactionHintMemory.StorageKey)).SetException(new JSException("full"));
    var cut = Open(WaitingOnBen());
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]").GetAttribute("data-peek").Should().Be("due"));

    Clock.Advance(ReactionHint.Wait);

    cut.WaitForAssertion(() => cut.Find("[data-testid=reaction-peek]"));
  }
}
