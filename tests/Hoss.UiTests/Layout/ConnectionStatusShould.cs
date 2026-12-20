using System.Net;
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

  [Fact]
  public void SayItIsTryingWhileTheServerIsSlowToAnswer()
  {
    var gate = Api.HoldBeforeArrival(Get, Live, 1);
    Api.Reply(Get, Live, HttpStatusCode.OK);
    var cut = Render<ConnectionBanner>();

    Clock.Advance(TimeSpan.FromSeconds(3));
    cut.WaitForAssertion(() => NoticeOf(cut).Should().Be("Trying to connect..."));

    gate.SetResult();
    cut.WaitForAssertion(() => NoticeOf(cut).Should().BeNull("the server answered: nothing is waiting any more"));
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
