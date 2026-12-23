using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Layout;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The iOS app's web view has no navigator.vibrate, so a host with native haptics passes a hook to AddHossUi
/// (<see cref="Haptics"/>). The page keeps one scheduler: Game sends the same cue to hoss-feedback.js as on the web, and
/// the module hands each pattern, when it is due, to the relay <see cref="HostHaptics"/> registered with it, which calls
/// the host. On the web nothing is registered and the module vibrates through the browser (docs/sound-and-haptics.md).
/// </summary>
public sealed class HostHapticsShould : UiTest
{
  private const int Ana = 1;
  private const string Module = "./_content/Hoss.Ui/hoss-feedback.js";

  private readonly List<string> _felt = [];

  private BunitJSModuleInterop Feedback()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("useHost", _ => true).SetVoidResult();
    module.SetupVoid("play", _ => true).SetVoidResult();
    return module;
  }

  private void InTheApp() => Services.AddSingleton(new Haptics(pattern =>
  {
    _felt.Add(pattern);
    return Task.CompletedTask;
  }));

  /// <summary>The relay the page registered with hoss-feedback.js (what the module calls back).</summary>
  private static HostHaptics Relay(BunitJSModuleInterop module) =>
    ((DotNetObjectReference<HostHaptics>)module.VerifyInvoke("useHost").Arguments[0]!).Value;

  /// <summary>What the module's scheduler does with a cue's buzzes in the app: each pattern, in time order, to the relay.</summary>
  private static async Task RunTheSchedule(BunitJSModuleInterop module, HostHaptics relay)
  {
    var buzzes = (IEnumerable<object>)module.Invocations["play"][^1].Arguments[1]!;
    foreach (var buzz in buzzes.OrderBy(b => (int)b.GetType().GetProperty("At")!.GetValue(b)!))
      await relay.Vibrate((string)buzz.GetType().GetProperty("Pattern")!.GetValue(buzz)!);
  }

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  [Fact]
  public void Register_the_hosts_haptics_with_the_feedback_module()
  {
    InTheApp();
    var module = Feedback();

    Render<HostHaptics>();

    module.VerifyInvoke("useHost").Arguments[0].Should().BeOfType<DotNetObjectReference<HostHaptics>>();
  }

  [Fact]
  public void Leave_vibration_to_the_browser_on_the_web()
  {
    var module = Feedback();

    Render<HostHaptics>();

    module.Invocations.Should().NotContain(i => i.Identifier == "useHost", "on the web hoss-feedback.js calls navigator.vibrate itself");
  }

  [Fact]
  public async Task Hand_every_pattern_to_the_host_by_its_name()
  {
    InTheApp();
    var module = Feedback();
    Render<HostHaptics>();
    var relay = Relay(module);

    foreach (var pattern in Enum.GetValues<Hoss.Ui.Table.Pattern>())
      await relay.Vibrate(pattern.ToString().ToLowerInvariant());

    _felt.Should().Equal("deal", "card", "turn", "win", "loss", "nudge", "trickwon", "tricklost", "hoss", "doublehoss", "handwon",
      "handlost", "bigwon", "biglost", "slam", "nudgeagain", "nudgelast", "heartbeat", "decisive", "flatline",
      "triumph");
  }

  [Fact]
  public async Task Relay_nothing_while_vibration_is_off()
  {
    InTheApp();
    var module = Feedback();
    Render<HostHaptics>();
    Settings.SetVibration(false);

    await Relay(module).Vibrate("turn");

    _felt.Should().BeEmpty();
  }

  [Fact]
  public async Task Feel_your_move_in_the_app_from_the_same_cue_as_the_web()
  {
    InTheApp();
    var module = Feedback();
    Render<HostHaptics>();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    var args = module.VerifyInvoke("play").Arguments;
    args.Should().HaveCount(4, "the app's taps go through the same scheduler as the web's (the fourth: the music's mood shifts)");
    args[1].Should().BeEquivalentTo(new[] { new { Pattern = "turn", At = 0 } });
    await RunTheSchedule(module, Relay(module));
    _felt.Should().Equal("turn");
  }

  [Fact]
  public async Task Feel_a_new_deal_in_the_app_as_one_tap_per_card_then_your_move()
  {
    InTheApp();
    var module = Feedback();
    Render<HostHaptics>();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 2 });

    Api.Game = Dealt(Hoss.Domain.GameStage.Bidding, dealer: 3, current: 0, "9H", "10H", "JH", "QH", "KH", "AH") with
    {
      HandNumber = 10, Bids = [],
    };
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    await RunTheSchedule(module, Relay(module));
    _felt.Should().Equal("deal", "deal", "deal", "deal", "deal", "deal", "turn");
  }

  [Fact]
  public async Task Send_the_app_no_tap_while_vibration_is_off()
  {
    InTheApp();
    Settings.SetVibration(false);
    var module = Feedback();
    Render<HostHaptics>();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").ClassList.Should().Contain("your-move"));
    // Sound is on by default, so the cue may still go out: with its sounds only, never a tap.
    module.Invocations.Where(i => i.Identifier == "play")
      .Where(i => ((System.Collections.IEnumerable)i.Arguments[1]!).Cast<object>().Any())
      .Should().BeEmpty("no call carries a tap");
    _felt.Should().BeEmpty();
  }

  [Fact]
  public async Task Hand_vibration_back_to_the_browser_when_the_page_closes()
  {
    InTheApp();
    var module = Feedback();
    Render<HostHaptics>();

    await DisposeComponentsAsync();

    module.Invocations.Where(i => i.Identifier == "useHost").Select(i => i.Arguments[0])
      .Should().HaveCount(2).And.EndWith((object?)null, "the module forgets the relay");
  }

  [Fact]
  public async Task Close_quietly_when_the_page_is_already_gone()
  {
    InTheApp();
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("useHost", i => i.Arguments[0] is not null).SetVoidResult();
    module.SetupVoid("useHost", i => i.Arguments[0] is null).SetException(new JSDisconnectedException("gone"));
    Render<HostHaptics>();

    await DisposeComponentsAsync();

    // A component's failed disposal does not throw here: bUnit's renderer reports it, as Blazor's does.
    Renderer.UnhandledException.IsCompleted.Should().BeFalse();
  }

  [Fact]
  public async Task Close_quietly_when_the_app_reloaded_the_page_under_it()
  {
    // The iOS app after a long pause (#211): iOS ended the web view's process, WebKit loaded the page again, and Blazor
    // disposes the old page's components while the new page is there. The module of the old page is gone from the new
    // one, so useHost(null) answers with a JSException (not the web's JSDisconnectedException). Escaping, it reached
    // Blazor's renderer as an unhandled error and the new page stopped: a blank table with Blazor's error banner.
    InTheApp();
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("useHost", i => i.Arguments[0] is not null).SetVoidResult();
    module.SetupVoid("useHost", i => i.Arguments[0] is null)
      .SetException(new JSException("JS object instance with ID 3 does not exist (has it been disposed?)."));
    Render<HostHaptics>();

    await DisposeComponentsAsync();

    // What the renderer reports here, a WebView's renderer sends to the page as NotifyUnhandledException.
    Renderer.UnhandledException.IsCompleted.Should().BeFalse("closing the old page must not fail the new one");
  }

  [Fact]
  public void Stay_quiet_when_the_page_cannot_take_the_relay()
  {
    InTheApp();
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("useHost", _ => true).SetException(new JSException("no module"));

    var render = () => Render<HostHaptics>();

    render.Should().NotThrow();
  }
}
