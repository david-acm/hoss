using System.Diagnostics;
using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.GetGame;
using Xunit.Abstractions;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.GetGame;

/// <summary>
/// What Hard's advice costs (docs/decisions/0010-server-sends-results.md, phase 3): every decision of seeded four-Hard
/// games is advised and timed, per kind of decision, and the times go to the test output. The bar is the read's
/// <see cref="AdviceCache.DefaultBudget"/>: past it a read takes Medium's advice instead, so nearly every advice must fit.
/// Timing on a shared machine is noisy, so this runs nightly with the bot strength bars, not per PR
/// (<c>dotnet test tests/Hoss.Tests -c Release --filter "FullyQualifiedName~AdviceCostShould"</c>).
/// </summary>
[Trait("Category", "BotStrength")]
public class AdviceCostShould(ITestOutputHelper output)
{
  private const int Games = 30;

  [Fact]
  public void Fit_nearly_every_advice_in_the_reads_budget()
  {
    Advise(seed: -1);   // the first calls pay for the JIT, which a running server has paid already
    var times = Enumerable.Range(0, Games).SelectMany(Advise).ToList();

    foreach (var kind in times.GroupBy(t => t.Decision).OrderBy(g => g.Key))
      output.WriteLine(Line(kind.Key.ToString(), [.. kind.Select(t => t.Milliseconds)]));
    output.WriteLine(Line("all", [.. times.Select(t => t.Milliseconds)]));

    var sorted = times.Select(t => t.Milliseconds).Order().ToList();
    sorted[(int)(sorted.Count * 0.99)].Should().BeLessThan(AdviceCache.DefaultBudget.TotalMilliseconds);
  }

  private static IEnumerable<(BotDecision Decision, double Milliseconds)> Advise(int seed)
  {
    var game = Given(FourBots(BotLevel.Hard, BotLevel.Hard, BotLevel.Hard, BotLevel.Hard));
    var rng = new Random(seed);
    var shuffler = new Shuffler(new Random(seed));
    var times = new List<(BotDecision, double)>();
    for (var moves = 0; moves < 2_000 && BotTurn.Due(game) is { } turn; moves++)
    {
      var view = BotView.For(game, turn.Seat)!;
      if (view.Decision != BotDecision.Deal)   // nothing to advise on a deal
      {
        var clock = Stopwatch.StartNew();
        Advisor.For(view, BotLevel.Hard, new Random(moves));
        times.Add((view.Decision, clock.Elapsed.TotalMilliseconds));
      }

      var move = BotBrain.Decide(view, BotLevel.Hard, rng);
      game = HossGame.Fold(game, BotMoves.Run(move, game.Players.Single(p => p.Seat == turn.Seat).Id, game, shuffler));
    }
    return times;
  }

  private static string Line(string kind, List<double> ms)
  {
    ms.Sort();
    double At(double q) => ms[Math.Min(ms.Count - 1, (int)(ms.Count * q))];
    return $"{kind}: {ms.Count} advices, median {At(0.5):0.00} ms, p95 {At(0.95):0.00} ms, p99 {At(0.99):0.00} ms, max {ms[^1]:0.00} ms";
  }
}
