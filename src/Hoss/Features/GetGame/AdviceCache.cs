using Hoss.Domain;
using Hoss.Domain.Bots;

namespace Hoss.Features.GetGame;

/// <summary>
/// Hard's advice for a seat's own move, worked out once per game, stream version and seat, and kept for re-reads (the
/// page re-reads on every push). Hard looks ahead over guessed deals, so it is the dearest thing a read does: one
/// advice is worked out at a time (production is one replica of half a CPU), and a read waits for it at most
/// <see cref="Budget"/>; past that it gets Medium's advice for the same move, and Hard's lands in the cache for the next
/// read. The guesses are seeded from the game, version and seat, so a seat gets the same advice on every read.
/// </summary>
public sealed class AdviceCache(TimeProvider clock)
{
  /// <summary>How long a read waits for Hard's advice before it takes Medium's.</summary>
  public static readonly TimeSpan DefaultBudget = TimeSpan.FromMilliseconds(250);

  /// <summary>The seats kept at most: past this the cache starts again (one entry per seat whose move it is).</summary>
  public const int MaxEntries = 1024;

  private readonly Dictionary<(int Game, int Seat), (long Version, Task<Advice?> Advice)> _entries = [];
  private readonly SemaphoreSlim _gate = new(1, 1);
  private int _computed;

  internal TimeSpan Budget { get; init; } = DefaultBudget;

  internal Func<BotView, Random, Advice?> Hard { get; init; } = (view, rng) => Advisor.For(view, BotLevel.Hard, rng);

  /// <summary>How many advices Hard has worked out (a re-read of the same version adds none).</summary>
  internal int Computed => _computed;

  /// <summary>The advice for <paramref name="seat"/>'s move in <paramref name="game"/>, or null when it has none to make.</summary>
  public async Task<Advice?> ForAsync(HossGame game, Seat seat, CancellationToken ct)
  {
    if (BotView.For(game, seat) is not { } view)
      return null;

    var key = (game.GameId.Value, seat.Number);
    var seed = Seed(game, seat);
    Task<Advice?> advice;
    lock (_entries)
    {
      if (!_entries.TryGetValue(key, out var entry) || entry.Version != game.Version)
      {
        if (_entries.Count >= MaxEntries)
          _entries.Clear();
        entry = (game.Version, Task.Run(() => WorkOutAsync(view, seed), CancellationToken.None));
        _entries[key] = entry;
      }
      advice = entry.Advice;
    }

    try
    {
      return await advice.WaitAsync(Budget, clock, ct);
    }
    catch (TimeoutException)
    {
      return Advisor.For(view, BotLevel.Medium, new Random(seed));
    }
  }

  private async Task<Advice?> WorkOutAsync(BotView view, int seed)
  {
    await _gate.WaitAsync();
    try
    {
      Interlocked.Increment(ref _computed);
      return Hard(view, new Random(seed));
    }
    finally
    {
      _gate.Release();
    }
  }

  internal static int Seed(HossGame game, Seat seat) => unchecked((int)((game.GameId.Value * 1_000_003L + game.Version) * Seat.Count + seat.Number));
}
