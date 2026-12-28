using Hoss.Features.Usage;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Components;

public sealed class SupportSheetShould : UiTest
{
  private IRenderedComponent<SupportSheet> Opened(Action? onClose = null)
  {
    var cut = Render<SupportSheet>(p => p.Add(s => s.OnClose, () => onClose?.Invoke()));
    cut.InvokeAsync(cut.Instance.OpenAndReport);
    return cut;
  }

  [Fact]
  public void OpenTheWebSupportLinkWithoutCrashing()
  {
    var cut = Opened();

    var link = cut.Find("a[data-testid=web-support]");
    link.GetAttribute("href").Should().Be("https://example.test/support");
    link.ClassList.Should().Contain("web-support");
  }

  [Theory]
  [InlineData("http://ko-fi.com/hoss")]
  [InlineData("javascript:alert(1)")]
  [InlineData("mailto:test@example.com")]
  public void RejectNonHttpsWebLinks(string url)
  {
    var tips = new Tips(webLink: new Uri(url));

    tips.WebLink.Should().BeNull();
    tips.Available.Should().BeFalse();
  }

  [Fact]
  public void SortNativeOffersBySizeFromCoffeeToFeast()
  {
    Services.AddSingleton(new Tips(
      loadOffers: () => Task.FromResult<IReadOnlyList<TipOffer>>(
      [
        new(TipSize.Feast, "$9.99"),
        new(TipSize.Coffee, "$1.99"),
        new(TipSize.Pizza, "$4.99"),
      ]),
      purchase: _ => Task.FromResult(TipResult.Cancelled)));

    var cut = Opened();

    cut.WaitForAssertion(() =>
      cut.FindAll("[data-testid=tip-offers] button")
        .Select(b => b.GetAttribute("data-testid"))
        .Should().Equal("tip-coffee", "tip-pizza", "tip-feast"));
  }

  [Fact]
  public void ShowUnavailableWhenTheStoreReturnsNoOffers()
  {
    Services.AddSingleton(new Tips(
      loadOffers: () => Task.FromResult<IReadOnlyList<TipOffer>>([]),
      purchase: _ => Task.FromResult(TipResult.Unavailable)));

    var cut = Opened();

    cut.WaitForAssertion(() =>
      TextOf(cut.Find("[data-testid=tip-unavailable]")).Should().Be("Tips are not available right now."));
  }

  [Fact]
  public void ShowThankYouRememberSupporterAndRecordUsageWhenThanked()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });   // the sheet only opens with TipJar on
    Services.AddSingleton(new Tips(
      loadOffers: () => Task.FromResult<IReadOnlyList<TipOffer>>([new(TipSize.Coffee, "$1.99")]),
      purchase: _ => Task.FromResult(TipResult.Thanked)));
    Api.Reply(HttpMethod.Post, "/api/usage", System.Net.HttpStatusCode.NoContent);

    var cut = Opened();
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").Should().NotBeNull());

    cut.Find("[data-testid=tip-coffee]").Click();

    cut.WaitForAssertion(() =>
      TextOf(cut.Find("[data-testid=tip-status]")).Should().Contain("Thank you"));
    JSInterop.Invocations.Should().Contain(i => i.Identifier == "localStorage.setItem"
      && i.Arguments.Count == 2 && (string?)i.Arguments[0] == SupporterMemory.StorageKey && (string?)i.Arguments[1] == "true");
    Api.Requests.Should().Contain(r => r.Method == HttpMethod.Post && r.PathAndQuery == "/api/usage"
      && r.Body != null && r.Body.Contains(nameof(UsageEvent.TipThanked)));
  }

  [Fact]
  public void ShowNothingWhenAPurchaseIsCancelled()
  {
    Services.AddSingleton(new Tips(
      loadOffers: () => Task.FromResult<IReadOnlyList<TipOffer>>([new(TipSize.Coffee, "$1.99")]),
      purchase: _ => Task.FromResult(TipResult.Cancelled)));

    var cut = Opened();
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").Should().NotBeNull());

    cut.Find("[data-testid=tip-coffee]").Click();

    cut.FindAll("[data-testid=tip-status]").Should().BeEmpty();
  }

  [Theory]
  [InlineData(TipResult.Failed, "couldn't be completed")]
  [InlineData(TipResult.Unavailable, "not available")]
  public void ShowAGentleMessageWhenAPurchaseFailsOrIsUnavailable(TipResult outcome, string expected)
  {
    Services.AddSingleton(new Tips(
      loadOffers: () => Task.FromResult<IReadOnlyList<TipOffer>>([new(TipSize.Pizza, "$4.99")]),
      purchase: _ => Task.FromResult(outcome)));

    var cut = Opened();
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-pizza]").Should().NotBeNull());

    cut.Find("[data-testid=tip-pizza]").Click();

    cut.WaitForAssertion(() =>
      TextOf(cut.Find("[data-testid=tip-status]")).Should().Contain(expected));
  }

  [Fact]
  public void CatchAnExceptionFromThePurchaseHookAndReEnableButtons()
  {
    Services.AddSingleton(new Tips(
      loadOffers: () => Task.FromResult<IReadOnlyList<TipOffer>>([new(TipSize.Coffee, "$1.99")]),
      purchase: _ => Task.FromException<TipResult>(new InvalidOperationException("StoreKit blew up"))));

    var cut = Opened();
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").Should().NotBeNull());

    var click = () => cut.Find("[data-testid=tip-coffee]").Click();

    click.Should().NotThrow();
    cut.WaitForAssertion(() =>
    {
      TextOf(cut.Find("[data-testid=tip-status]")).Should().Contain("couldn't be completed");
      cut.Find("[data-testid=tip-coffee]").HasAttribute("disabled").Should().BeFalse();
    });
  }

  [Fact]
  public void TakeFocusOnOpenAndCloseOnEscape()
  {
    var closed = 0;
    var cut = Opened(onClose: () => closed++);

    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 1);
    cut.Find("[data-testid=support-sheet]").KeyDown(new KeyboardEventArgs { Key = "Escape" });

    closed.Should().Be(1);
  }

  [Fact]
  public void StartAfreshWhenOpenedAgain()
  {
    var loads = 0;
    Services.AddSingleton(new Tips(
      loadOffers: () =>
      {
        loads++;
        return Task.FromResult<IReadOnlyList<TipOffer>>([new(TipSize.Coffee, "$1.99")]);
      },
      purchase: _ => Task.FromResult(TipResult.Failed)));
    var cut = Opened();
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").Should().NotBeNull());
    cut.Find("[data-testid=tip-coffee]").Click();
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-status]").Should().NotBeNull());
    cut.Find("[data-testid=close-support]").Click();

    cut.InvokeAsync(cut.Instance.OpenAndReport);

    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").Should().NotBeNull());
    loads.Should().Be(2, "the store's prices are asked for again");
    cut.FindAll("[data-testid=tip-status]").Should().BeEmpty("the last message is gone");
    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2);
  }

  [Fact]
  public void ShowNoOldPricesWhileTheNewOnesLoad()
  {
    var newPrices = new TaskCompletionSource<IReadOnlyList<TipOffer>>();
    var loads = 0;
    Services.AddSingleton(new Tips(
      loadOffers: () => ++loads == 1 ? Task.FromResult<IReadOnlyList<TipOffer>>([new(TipSize.Coffee, "$1.99")]) : newPrices.Task,
      purchase: _ => Task.FromResult(TipResult.Failed)));
    var cut = Opened();
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").TextContent.Should().Contain("$1.99"));
    cut.Find("[data-testid=close-support]").Click();

    cut.InvokeAsync(cut.Instance.OpenAndReport);

    cut.WaitForAssertion(() => loads.Should().Be(2));
    cut.Find("[data-testid=support-sheet]");
    cut.FindAll("[data-testid=tip-offers]").Should().BeEmpty("the store has not answered yet");

    cut.InvokeAsync(() => newPrices.SetResult([new(TipSize.Coffee, "$2.49")]));

    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").TextContent.Should().Contain("$2.49"));
  }

  [Fact]
  public void CloseOnlyTheSupportSheetWhenEscapeIsPressedOverSettings()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    var settingsClosed = 0;
    var cut = Render<SettingsSheet>(p => p.Add(s => s.Open, true).Add(s => s.OnClose, () => { settingsClosed++; }));

    cut.Find("[data-testid=support-hoss]").Click();
    cut.Find("[data-testid=support-sheet]").Should().NotBeNull();

    cut.Find("[data-testid=support-sheet]").KeyDown(new KeyboardEventArgs { Key = "Escape" });

    cut.FindAll("[data-testid=support-sheet]").Should().BeEmpty();
    settingsClosed.Should().Be(0);
  }

  [Theory]
  [InlineData("https://ko-fi.com/hoss", "https://ko-fi.com/hoss")]
  [InlineData("http://ko-fi.com/hoss", null)]
  [InlineData("javascript:alert(1)", null)]
  [InlineData("/relative", null)]
  [InlineData("", null)]
  [InlineData(null, null)]
  public void ParseOnlyHttpsConfiguredWebLinks(string? configured, string? expected)
  {
    Tips.ParseWebLink(configured)?.ToString().Should().Be(expected);
  }

  [Fact]
  public void ShowUnavailableWhenLoadingTheOffersThrows()
  {
    Services.AddSingleton(new Tips(
      loadOffers: () => Task.FromException<IReadOnlyList<TipOffer>>(new InvalidOperationException("store unreachable")),
      purchase: _ => Task.FromResult(TipResult.Unavailable)));

    var cut = Opened();

    cut.WaitForAssertion(() =>
      TextOf(cut.Find("[data-testid=tip-unavailable]")).Should().Be("Tips are not available right now."));
  }

  [Fact]
  public async Task IgnoreASecondTapWhileAPurchaseIsStillWaiting()
  {
    var pending = new TaskCompletionSource<TipResult>(TaskCreationOptions.RunContinuationsAsynchronously);
    var calls = 0;
    Services.AddSingleton(new Tips(
      loadOffers: () => Task.FromResult<IReadOnlyList<TipOffer>>([new(TipSize.Coffee, "$1.99"), new(TipSize.Pizza, "$4.99")]),
      purchase: _ => { calls++; return pending.Task; }));

    var cut = Opened();
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").Should().NotBeNull());

    var first = cut.Find("[data-testid=tip-coffee]").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
    cut.WaitForAssertion(() => calls.Should().Be(1));
    await cut.Find("[data-testid=tip-pizza]").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

    calls.Should().Be(1);
    pending.SetResult(TipResult.Cancelled);
    await first;
    cut.WaitForAssertion(() => cut.Find("[data-testid=tip-coffee]").HasAttribute("disabled").Should().BeFalse());
  }
}
