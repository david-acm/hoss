using Bunit.TestDoubles;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Theme;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Hoss.UiTests.Harness;

/// <summary>A bUnit context with MudBlazor, a scripted API and a socket-free hub client.</summary>
public abstract class UiTest : BunitContext, IAsyncLifetime
{
  // MudBlazor registers services that are only IAsyncDisposable, so the container must be disposed
  // asynchronously; xunit 2 awaits this before its synchronous Dispose (then a no-op).
  Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

  async Task IAsyncLifetime.DisposeAsync() => await ((IAsyncDisposable)this).DisposeAsync();

  protected UiTest()
  {
    JSInterop.Mode = JSRuntimeMode.Loose;
    Services.AddMudServices();
    Services.AddScoped(_ => new VisitClient(new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") }));
    Services.AddScoped<VisitUsage>();
    Services.AddScoped<FeedbackClient>();
    Services.AddScoped<ServerSettingsClient>();
    Services.AddScoped(sp => new GameSession(sp.GetRequiredService<VisitClient>()));
    Services.AddScoped<GameHubClient>(_ => Hub);
    Services.AddScoped(sp => new ConnectionStatus(Api, sp.GetRequiredService<ApiAddress>(), Clock));
    Services.AddSingleton(new ApiAddress(new Uri("http://localhost/")));
    Services.AddSingleton(new ExternalLinks());   // the web: pages outside the game open a new tab
    Services.AddSingleton(new Haptics());   // the web: the browser vibrates
    Services.AddSingleton(new MotionAccess());   // the web: the browser asks for the tilt itself
    Services.AddSingleton(new ScreenLock());   // the web: the browser keeps the screen on
    Services.AddSingleton(new Tips(webLink: new Uri("https://example.test/support")));
    Services.AddSingleton(new AppStoreListing(AppStoreListing.DefaultUrl));   // the tip link in component tests
    Services.AddScoped(_ => new ThemeService(HossThemes.All));
    Services.AddScoped<Hoss.Ui.Text.UiLanguage>();
    Services.AddScoped<GameSettings>();
    Services.AddScoped<SeatMemory>();
    Services.AddScoped<BotLevelMemory>();
    Services.AddScoped<LessonMemory>();
    Services.AddScoped<PlayerMemory>();
    Services.AddScoped<JustStarted>();
    Services.AddScoped<FirstVisit>();
    Services.AddScoped<NewTable>();
    Services.AddScoped<SettingsMemory>();
    Services.AddScoped<WhatsNewMemory>();
    Services.AddScoped<ReactionHintMemory>();
    Services.AddScoped<SupporterMemory>();
    Services.AddScoped<TipPromptMemory>();
    Services.AddScoped<Hoss.Ui.Records.RecordMemory>();
    Services.AddSingleton(ReviewHookForTests);   // the web: no rating prompt unless a test plays the iOS app
    Services.AddScoped(sp => new ReviewAsk(sp.GetRequiredService<ReviewHook>(), sp.GetRequiredService<Microsoft.JSInterop.IJSRuntime>(), Clock, Flags, sp.GetRequiredService<VisitUsage>()));   // the web: no rating prompt
    Services.AddSingleton(_ => new Hoss.Ui.WhatsNew.ReleaseNotes([]));   // no notes unless a test gives some (WhatsNewShould)
    Services.AddSingleton(new Sharing());   // the web: the browser's own share sheet, where it has one
    Services.AddSingleton<TimeProvider>(Clock);
    Services.AddSingleton(Flags);   // the defaults until a test sets a flag
    Services.AddSingleton(new FeatureFetch());   // the web: the server keeps the flags
    Services.AddScoped<FeatureMemory>();
    Services.AddSingleton(new AppVersionCheck());
    Services.AddScoped<AppVersionMemory>();
    Services.AddSingleton(_ => new SeasonCalendar(Clock));   // the clock reads December: Christmas, where a provider draws it
    Services.AddSingleton(_ => new Greeter(Clock, count => Pick(count)));   // the landing page's greeting: the line Pick says
    Services.AddSingleton(sp => new SeasonIcons(sp.GetRequiredService<SeasonCalendar>(), Flags));   // the last calendar a test adds
  }

  /// <summary>The rating prompt's host hook: none, as on the web, unless a test sets one (ReviewAskShould).</summary>
  internal ReviewHook ReviewHookForTests { get; } = new();

  protected FakeApi Api { get; } = new();

  protected FakeHub Hub { get; } = new();

  /// <summary>The process's feature flags (docs/feature-flags.md): the defaults until a test sets one.</summary>
  protected FeatureFlags Flags { get; } = new();

  /// <summary>The clock the card motion times its queue with; it only moves when a test advances it.</summary>
  protected FakeClock Clock { get; } = new();

  /// <summary>Which greeting line the landing page picks, given how many there are: the first unless a test says.</summary>
  protected Func<int, int> Pick { get; set; } = _ => 0;

  protected NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

  protected VisitClient VisitClient => Services.GetRequiredService<VisitClient>();

  protected VisitUsage VisitUsage => Services.GetRequiredService<VisitUsage>();

  protected ServerSettingsClient ServerSettings => Services.GetRequiredService<ServerSettingsClient>();

  protected GameSession Session => Services.GetRequiredService<GameSession>();

  protected JustStarted Started => Services.GetRequiredService<JustStarted>();

  protected GameSettings Settings => Services.GetRequiredService<GameSettings>();

  /// <summary>An element's text as a reader sees it: whitespace runs collapsed to one space.</summary>
  protected static string TextOf(AngleSharp.Dom.IElement element) =>
    System.Text.RegularExpressions.Regex.Replace(element.TextContent, @"\s+", " ").Trim();

  protected static PlayerView Player(int id, string name, int seat, bool ready = false) =>
    new(id, name, new Seat(seat).Team, seat, ready, Cards: 0);

  protected static GameResponse Game(int gameId, params PlayerView[] players) =>
    new(gameId, players, players.Length == 4 && players.All(p => p.Ready), Hand: []);
}
