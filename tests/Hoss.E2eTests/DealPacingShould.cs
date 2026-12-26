using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// The deal and the first bids, timed on a phone (#413, from #352): one bot table at 390×844, in both themes and with
/// reduced motion. The page records when each dealt card of the player's hand lands, when the bidding opens (the bids on
/// the felt or the bid pad first drawn), when the first bot's bid is drawn and when the bid pad is; the check fails if any
/// bid or the bid pad is drawn before the hand has landed. Every moment is read from the page (its animation events and
/// what it adds to the document), never from a sleep. Each run leaves, in
/// <c>test-results/motion/deal-pacing/&lt;variant&gt;/</c>, a strip of the frames painted (<c>strip.png</c>, every frame in
/// <c>frames/</c>) and its timing row, and <c>test-results/motion/deal-pacing.md</c> holds the table of every variant run:
/// the output a PR that changes table motion shows (CLAUDE.md).
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class DealPacingShould(HossAppFixture app)
{
  public const string Check = "deal-pacing";

  // Recorded into window.hossPacing from the first paint, on every page the context opens (wall-clock ms).
  private const string Recorder = """
    (() => {
      const now = () => performance.timeOrigin + performance.now();
      const p = window.hossPacing = { dealStart: null, landed: [], handLanded: null, biddingOpen: null, firstBid: null, bidPad: null };
      const landing = new Set();
      const dealt = e => e.target instanceof Element && e.target.matches('[data-testid=hand] .playing-card[data-motion=dealt]')
        && /^card-(deal|fade)/.test(e.animationName);
      document.addEventListener('animationstart', e => { if (dealt(e) && p.dealStart === null) p.dealStart = now(); }, true);
      document.addEventListener('animationend', e => {
        if (!dealt(e) || landing.has(e.target)) return;
        landing.add(e.target);
        p.landed.push(now());
        if (p.landed.length === 6) p.handLanded = now();
      }, true);
      const seen = (key, selector) => { if (p[key] === null && document.querySelector(selector)) p[key] = now(); };
      new MutationObserver(() => {
        seen('biddingOpen', '[data-testid=bid-cards], [data-testid=bid-pad]');
        seen('firstBid', '[data-testid=bid-cards] > .slot:not(:has([data-testid=bid-next]))');
        seen('bidPad', '[data-testid=bid-pad]');
      }).observe(document, { subtree: true, childList: true });
    })();
    """;

  public static TheoryData<string, bool, int> Repeated()
  {
    var runs = new TheoryData<string, bool, int>();
    for (var run = 1; run <= 6; run++)
    {
      runs.Add("wood", false, run);
      runs.Add("neon", false, run);
      runs.Add("wood", true, run);
    }
    return runs;
  }

  [Theory]
  [MemberData(nameof(Repeated))]
  public async Task HoldTheBidsAndTheBidPadUntilTheDealtHandHasLanded(string theme, bool reducedMotion, int run)
  {
    _ = run;
    var variant = $"{theme}-{(reducedMotion ? "reduced-motion" : "motion")}";
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = 390, Height = 844 },
      HasTouch = true,
      ReducedMotion = reducedMotion ? ReducedMotion.Reduce : ReducedMotion.NoPreference,
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    await context.AddInitScriptAsync(Recorder);
    var page = await context.NewPageAsync();
    await using var capture = await MotionCapture.StartAsync(page);

    // One bot table, as a player starts it: the bot on seat 1 deals, and both bots before the player bid at once
    // (the E2E host's FirstBidDelay is 0), so the page alone holds their bids until the deal has landed.
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("David");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));

    // The pairing reveal plays first; then the deal, the bidding and the first bot bid. The bid pad comes once the
    // bidding reaches the player, unless a bot's bid ends it before.
    await page.WaitForFunctionAsync("() => window.hossPacing.handLanded !== null && window.hossPacing.firstBid !== null",
      null, new() { Timeout = 30_000 });
    await page.WaitForFunctionAsync(
      "() => window.hossPacing.bidPad !== null || !document.querySelector('[data-scene=Bidding]')", null, new() { Timeout = 15_000 });

    var pacing = JsonSerializer.Deserialize<Pacing>(await page.EvaluateAsync<string>("() => JSON.stringify(window.hossPacing)"),
      JsonSerializerOptions.Web)!;
    var row = pacing.Row(variant);
    var directory = MotionCapture.DirectoryOf(Check, variant);
    Directory.CreateDirectory(directory);
    await File.WriteAllTextAsync(Path.Join(directory, "timing.md"), Header + row + "\n");
    await capture.WriteAsync(app.Browser, directory, pacing.DealStart!.Value,
      new[] { pacing.FirstBid, pacing.BidPad, pacing.BiddingOpen }.Max()!.Value, pacing.Moments());
    await WriteTableAsync();

    pacing.HandLanded.Should().NotBeNull($"all six dealt cards land ({row})");
    pacing.AfterLanding(pacing.BiddingOpen).Should().BeGreaterThanOrEqualTo(0, $"the bidding opens only once the hand has landed ({row})");
    pacing.AfterLanding(pacing.FirstBid).Should().BeGreaterThanOrEqualTo(0, $"no bot's bid is drawn before the hand has landed ({row})");
    pacing.AfterLanding(pacing.BidPad).Should().BeGreaterThanOrEqualTo(0, $"the bid pad comes only once the hand has landed ({row})");
  }

  private const string Header = """
    | Variant | Hand landed | Bidding opens | First bot bid | Bid pad | Rest after landing | Bid before landing? |
    |---|---|---|---|---|---|---|

    """;

  /// <summary>Gathers every variant's row into <c>test-results/motion/deal-pacing.md</c>, the table a PR shows.</summary>
  private static async Task WriteTableAsync()
  {
    var root = Path.GetDirectoryName(MotionCapture.DirectoryOf(Check, "x"))!;
    var rows = Directory.GetDirectories(root).Order()
      .Select(d => Path.Join(d, "timing.md"))
      .Where(File.Exists)
      .Select(f => File.ReadAllLines(f).Last(l => l.StartsWith("| ", StringComparison.Ordinal)));
    await File.WriteAllTextAsync(Path.Join(Path.GetDirectoryName(root)!, $"{Check}.md"),
      "### Deal and first bids at 390×844 (ms from the first dealt card, DealPacingShould)\n\n" + Header + string.Join("\n", rows) + "\n");
  }

  /// <summary>window.hossPacing: wall-clock ms of each moment, or null when it never came.</summary>
  private sealed record Pacing(double? DealStart, double[] Landed, double? HandLanded, double? BiddingOpen, double? FirstBid, double? BidPad)
  {
    /// <summary>How long after the hand landed <paramref name="at"/> came, in ms: negative is too early; 0 when it never came.</summary>
    public double AfterLanding(double? at) => at is { } t && HandLanded is { } landed ? Math.Round(t - landed) : 0;

    private string Ms(double? at) => at is { } t ? MotionCapture.Offset(t - DealStart!.Value) : "—";

    private bool Early => HandLanded is not { } landed
      || new[] { BiddingOpen, FirstBid, BidPad }.Any(m => m is { } at && at < landed);

    public string Row(string variant) =>
      $"| {variant} | {Ms(HandLanded)} | {Ms(BiddingOpen)} | {Ms(FirstBid)} | {Ms(BidPad)} | "
      + (HandLanded is { } h && BiddingOpen is { } b ? string.Create(CultureInfo.InvariantCulture, $"{b - h:0}") : "—")
      + $" | {(Early ? "**yes: fails**" : "no")} |";

    public IReadOnlyList<(string Name, double At)> Moments() =>
      new (string Name, double? At)[]
        {
          ("deal starts", DealStart), ("hand landed", HandLanded), ("bidding opens", BiddingOpen),
          ("first bot bid", FirstBid), ("bid pad", BidPad),
        }
        .Where(m => m.At is not null)
        .Select(m => (m.Name, m.At!.Value))
        .ToList();
  }
}
