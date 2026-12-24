using Hoss.Domain;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Theme;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Hoss.E2eTests;

/// <summary>
/// Draws the picture a shared link shows (src/Hoss.Web/wwwroot/link-preview.jpg, 1200×630): the
/// game's own sign and cards (<see cref="Logo"/>, <see cref="PlayingCard"/>) on the wooden table, out of season. Never per
/// PR: its own category (no E2E shard lists it), and it does nothing unless <c>HOSS_LINK_PREVIEW=1</c>.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "LinkPreviewPicture")]
public sealed class LinkPreviewPictureShould(HossAppFixture app)
{
  public const string Switch = "HOSS_LINK_PREVIEW";

  /// <summary>The top of a spades hand: the right bar, the left bar, then A K Q (docs/rules.md, 6).</summary>
  private static readonly Card[] Hand =
  [
    new(Rank.Jack, Suit.Spades), new(Rank.Jack, Suit.Clubs),
    new(Rank.Ace, Suit.Spades), new(Rank.King, Suit.Spades), new(Rank.Queen, Suit.Spades),
  ];

  [Fact]
  public async Task DrawTheSignAndAHandOfSpades()
  {
    if (Environment.GetEnvironmentVariable(Switch) != "1")
      return;   // by hand only: assets/logo/README.md

    var sign = await RenderAsync<Logo>([]);
    var cards = new List<string>();
    foreach (var card in Hand)
      cards.Add(await RenderAsync<PlayingCard>(new() { [nameof(PlayingCard.Card)] = card, [nameof(PlayingCard.Trump)] = Suit.Spades }));

    var page = await app.Browser.NewPageAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 1200, Height = 630 } });
    await page.GotoAsync("/health/live");   // the site's origin, for its fonts and textures, with no app on it
    await page.SetContentAsync($$"""
      <!DOCTYPE html>
      <base href="{{app.BaseUrl}}/">
      <link rel="stylesheet" href="{{app.BaseUrl}}/Hoss.Web.styles.css">
      <style>{{HossFonts.Css}}</style>
      <style>
        :root { {{HossThemes.Wood.CssVariables}} }
        body { margin: 0; width: 1200px; height: 630px; overflow: hidden; position: relative; background: var(--hoss-page); }
        .sign { position: absolute; left: 26px; top: 100px; width: 562px; }
        .sign svg { display: block; width: 100%; height: auto; }
        .hand { position: absolute; left: 0; top: 0; --card-w: 200px; }
        .hand > span { position: absolute; left: calc(614px + var(--i) * 69px); top: calc(164px + var(--drop)); transform: rotate(var(--turn)); transform-origin: 50% 130%; }
        .hand .bar { display: none; }   /* a card's right corner is under the next card */
      </style>
      <div class="sign">{{sign}}</div>
      <div class="hand">{{string.Concat(cards.Select((c, i) => $"<span style=\"--i:{i};--turn:{(i - 2) * 7}deg;--drop:{(i - 2) * (i - 2) * 5}px\">{c}</span>"))}}</div>
      """);
    await page.EvaluateAsync("() => document.fonts.ready");
    await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

    await page.ScreenshotAsync(new()
    {
      Path = Path.Join(Screens.RepositoryRoot(), "src", "Hoss.Web", "wwwroot", "link-preview.jpg"),
      Type = ScreenshotType.Jpeg,
      Quality = 85,
    });
  }

  /// <summary>One of the game's components as markup, with the services it asks for and no season.</summary>
  private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
  {
    await using var services = new ServiceCollection().AddLogging().AddHossUi(new Uri("https://playhoss.app/")).AddScoped<IJSRuntime, NoBrowser>().BuildServiceProvider();
    await using var scope = services.CreateAsyncScope();
    await using var renderer = new HtmlRenderer(scope.ServiceProvider, services.GetRequiredService<ILoggerFactory>());
    return await renderer.Dispatcher.InvokeAsync(async () =>
      (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString());
  }

  private sealed class NoBrowser : IJSRuntime
  {
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new InvalidOperationException("No browser.");

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
  }
}
