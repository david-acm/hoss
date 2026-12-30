using System.Net;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Layout;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The upfront connection status (#332): offline or unable to reach the server, Hoss says so before any tap; a slow or
/// reconnecting connection says it is trying; both clear by themselves once the server answers again.
/// </summary>
public sealed class ConnectionStatusShould : UiTest
{
  private static readonly HttpMethod Get = HttpMethod.Get;
  private const string Live = "/health/live";

  /// <summary>The friendly wait is switched on, as it is once the owner turns it on (docs/waiting.md); off has its own tests.</summary>
  public ConnectionStatusShould() => WaitingMessages(on: true);

  private void WaitingMessages(bool on, bool tipJar = false) =>
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.WaitingMessages] = on, [HossFeatures.TipJar] = tipJar });

  private ConnectionStatus Status => Services.GetRequiredService<ConnectionStatus>();

  private int Checks() => Api.Requests.Count(r => r.PathAndQuery == Live);

  private IRenderedComponent<ConnectionBanner> Banner()
  {
    Api.Reply(Get, Live, HttpStatusCode.OK);
    return Render<ConnectionBanner>();
  }

  private static string? NoticeOf(IRenderedComponent<ConnectionBanner> cut) =>
    cut.FindAll("[data-testid=connection-status]").Select(TextOf).SingleOrDefault();

  [Fact]
  public void SayNothingWhileTheServerAnswers()
  {
    var cut = Banner();

    cut.WaitForAssertion(() => Checks().Should().Be(1, "the page checks the server once when it opens"));
    NoticeOf(cut).Should().BeNull();
  }

  [Fact]
  public void SayUpFrontThatThePlayerIsOfflineWhenTheDeviceHasNoNetwork()
  {
    var cut = Banner();

    cut.InvokeAsync(() => Status.BrowserOnline(false));

    cut.WaitForAssertion(() => NoticeOf(cut).Should().Be("You're offline — Hoss will be ready to play once you're back online"));
    cut.Find("[data-testid=connection-status]").GetAttribute("role").Should().Be("status");
  }

  [Fact]
  public void SayThePlayerIsOfflineWhenTheServerCannotBeReached()
  {
    Api.Unreachable(Get, Live);
    var cut = Render<ConnectionBanner>();

    cut.WaitForAssertion(() => NoticeOf(cut).Should().Be("You're offline — Hoss will be ready to play once you're back online"));
  }

  /// <summary>The server is asleep, most likely (docs/waiting.md): the wait is told as the table being set.</summary>
  [Fact]
  public void SayTheTableIsBeingSetWhileTheServerIsSlowToAnswer()
  {
    var gate = Api.HoldBeforeArrival(Get, Live, 1);
    Api.Reply(Get, Live, HttpStatusCode.OK);
    var cut = Render<ConnectionBanner>();

    Clock.Advance(TimeSpan.FromSeconds(3));
    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=waiting-line]")).Should().Be("We're setting up the table..."));

    gate.SetResult();
    cut.WaitForAssertion(() => NoticeOf(cut).Should().BeNull("the server answered: nothing is waiting any more"));
    cut.FindAll("[data-testid=waiting-card]").Should().BeEmpty();
  }

  /// <summary>With the flag off the notice is the one it was: a small pill, no card and no way to tip.</summary>
  [Fact]
  public void SayItIsTryingWithTheWaitingMessagesOff()
  {
    WaitingMessages(on: false, tipJar: true);
    var gate = Api.HoldBeforeArrival(Get, Live, 1);
    Api.Reply(Get, Live, HttpStatusCode.OK);
    var cut = Render<ConnectionBanner>();

    Clock.Advance(TimeSpan.FromSeconds(3));

    cut.WaitForAssertion(() => NoticeOf(cut).Should().Be("Trying to connect..."));
    cut.FindAll("[data-testid=waiting-card]").Should().BeEmpty();
    cut.Find("[data-testid=connection-status]").ClassList.Should().NotContain("telling", "the card's own place and size are not the pill's");
    gate.SetResult();
    cut.WaitForAssertion(() => NoticeOf(cut).Should().BeNull());
  }

  [Fact]
  public void SayTheTableIsBeingSetWhileACallOfThePageWaits()
  {
    var cut = Banner();
    cut.WaitForAssertion(() => Checks().Should().Be(1));

    using var call = Status.Calling();
    Clock.Advance(TimeSpan.FromSeconds(2));
    cut.FindAll("[data-testid=waiting-card]").Should().BeEmpty("most calls are answered at once");
    Clock.Advance(TimeSpan.FromSeconds(1));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=waiting-card]").Should().ContainSingle());

    call.Dispose();
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=waiting-card]").Should().BeEmpty());
  }

  [Fact]
  public void WaitForEveryCallThatIsStillOnItsWay()
  {
    var cut = Banner();
    cut.WaitForAssertion(() => Checks().Should().Be(1));
    using var first = Status.Calling();
    using var second = Status.Calling();
    Clock.Advance(TimeSpan.FromSeconds(3));

    first.Dispose();
    first.Dispose();   // disposed twice counts once
    Status.Notice.Should().Be(ConnectionNotice.Trying);

    second.Dispose();
    Status.Notice.Should().Be(ConnectionNotice.None);
  }

  [Fact]
  public void SayNothingOfACallThatWasAnsweredInTime()
  {
    var changes = 0;
    Status.Changed += () => changes++;

    Status.Calling().Dispose();
    Clock.Advance(TimeSpan.FromMinutes(1));

    Status.Notice.Should().Be(ConnectionNotice.None);
    changes.Should().Be(0);
  }

  /// <summary>Hidden from the eye, and the one thing a screen reader hears: not a new line every three seconds.</summary>
  [Fact]
  public void ReadTheWaitOutOnce()
  {
    var gate = Api.HoldBeforeArrival(Get, Live, 1);
    var cut = Render<ConnectionBanner>();
    Clock.Advance(TimeSpan.FromSeconds(3));

    cut.WaitForAssertion(() => TextOf(cut.Find(".connection-text")).Should().Be("Getting Hoss ready. One moment."));
    cut.Find("[data-testid=waiting-line]").Closest("[aria-hidden=true]").Should().NotBeNull();
    gate.SetResult();
  }

  /// <summary>At the table the hand and the bid pad need the room: the line alone, no way to tip.</summary>
  [Fact]
  public void KeepItToOneLineAtTheTable()
  {
    WaitingMessages(on: true, tipJar: true);
    Navigation.NavigateTo("/games/4242/play?playerId=1");
    var gate = Api.HoldBeforeArrival(Get, Live, 1);
    var cut = Render<ConnectionBanner>();
    Clock.Advance(TimeSpan.FromSeconds(3));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=waiting-line]").Should().ContainSingle());
    cut.FindAll("[data-testid=waiting-support]").Should().BeEmpty();
    gate.SetResult();
  }

  [Fact]
  public void KeepTheWaysToTipOpenOnceTheServerAnswers()
  {
    WaitingMessages(on: true, tipJar: true);
    var gate = Api.HoldBeforeArrival(Get, Live, 1);
    Api.Reply(Get, Live, HttpStatusCode.OK);
    var cut = Render<ConnectionBanner>();
    Clock.Advance(TimeSpan.FromSeconds(3));
    cut.WaitForElement("[data-testid=waiting-support]").Click();
    cut.FindAll("[data-testid=support-sheet]").Should().ContainSingle();

    gate.SetResult();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=waiting-card]").Should().BeEmpty());
    cut.FindAll("[data-testid=support-sheet]").Should().ContainSingle("the player opened it and closes it");
  }

  [Fact]
  public void SayNothingWhileACheckIsMerelyUnderWay()
  {
    var gate = Api.HoldBeforeArrival(Get, Live, 1);
    Api.Reply(Get, Live, HttpStatusCode.OK);
    var cut = Render<ConnectionBanner>();

    Clock.Advance(TimeSpan.FromSeconds(1));
    NoticeOf(cut).Should().BeNull("a quick check is not a slow connection");
    gate.SetResult();
  }

  [Fact]
  public void ClearTheOfflineNoticeByItselfOnceTheServerAnswersAgain()
  {
    Api.Unreachable(Get, Live);
    var cut = Render<ConnectionBanner>();
    cut.WaitForAssertion(() => NoticeOf(cut).Should().NotBeNull());

    Api.Reply(Get, Live, HttpStatusCode.OK);
    Clock.Advance(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() => NoticeOf(cut).Should().BeNull());
  }

  [Fact]
  public void SayItIsReconnectingWhenTheNetworkComesBackAndClearOnceTheServerAnswers()
  {
    var cut = Banner();
    cut.InvokeAsync(() => Status.BrowserOnline(false));
    cut.WaitForAssertion(() => NoticeOf(cut).Should().StartWith("You're offline"));

    var gate = Api.HoldBeforeArrival(Get, Live, 2);
    cut.InvokeAsync(() => Status.BrowserOnline(true));
    cut.WaitForAssertion(() => NoticeOf(cut).Should().Be("Reconnecting..."));

    gate.SetResult();
    cut.WaitForAssertion(() => NoticeOf(cut).Should().BeNull());
  }

  [Fact]
  public void CheckAgainAsSoonAsTheNetworkComesBack()
  {
    var cut = Banner();
    cut.WaitForAssertion(() => Checks().Should().Be(1));
    cut.InvokeAsync(() => Status.BrowserOnline(false));

    cut.InvokeAsync(() => Status.BrowserOnline(true));

    cut.WaitForAssertion(() => Checks().Should().Be(2));
  }

  [Fact]
  public void NotKeepCheckingWhileTheServerAnswers()
  {
    var cut = Banner();
    cut.WaitForAssertion(() => Checks().Should().Be(1));

    Clock.Advance(TimeSpan.FromMinutes(2));

    Checks().Should().Be(1, "a healthy connection is not polled");
  }

  [Fact]
  public void ShowTheNoticeOnEveryScreen()
  {
    Api.Unreachable(Get, Live);

    var cut = Render<MainLayout>();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=connection-status]").Should().ContainSingle());
  }

  [Fact]
  public void SayItInSpanish()
  {
    Api.Unreachable(Get, Live);
    var cut = Render<ConnectionBanner>(p => p.AddCascadingValue(Words.Spanish));

    cut.WaitForAssertion(() => NoticeOf(cut).Should().Be("Estás sin conexión — Hoss estará listo para jugar cuando vuelvas a conectarte"));
  }
}
