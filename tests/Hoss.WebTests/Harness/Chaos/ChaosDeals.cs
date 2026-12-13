using Polecat;
using Polecat.Services;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The chaos hosts' shuffle randomness. By default it is the integration tests' <see cref="SeededRandom"/> stream (seed
/// <see cref="AppFixture.ShuffleSeed"/>, reseeded before every test), so the scripted experiments deal as before.
/// <see cref="KeyBy"/> switches it to a deck chosen by the run's seed and the number of hands already committed (#98):
/// every shuffle until the next deal commits gives the same deck, so a deal that loses a race, is tapped twice or is
/// retried after a fault never changes the cards the hand is played with, and one seed always deals the same game.
/// The count comes from Polecat's commits (<see cref="IDocumentSessionListener.AfterCommitAsync"/>), on every host.
/// </summary>
public sealed class ChaosDeals : Random, IDocumentSessionListener
{
  private Random _inner = new(AppFixture.ShuffleSeed);
  private int? _seed;
  private int _dealt;

  /// <summary>Hands dealt and committed since the last <see cref="Reset"/>, on any game.</summary>
  public int Dealt => Volatile.Read(ref _dealt);

  /// <summary>From now on, deal the deck of (<paramref name="seed"/>, hands committed so far).</summary>
  public void KeyBy(int seed) => _seed = seed;

  /// <summary>Back to the tests' default stream, from its start.</summary>
  public void Reset()
  {
    _seed = null;
    Volatile.Write(ref _dealt, 0);
    _inner = new Random(AppFixture.ShuffleSeed);
  }

  /// <summary>
  /// A keyed shuffle's own stream, per thread: Random.Shuffle runs synchronously on one thread, so two deals shuffled at
  /// once (a double tap, a bot and a person) each draw the whole deck from their own stream instead of interleaving one.
  /// </summary>
  private readonly ThreadLocal<Random?> _keyed = new();

  // Random.Shuffle draws Next(i, n) for i = 0, 1, ...: Next(0, n) is the start of a shuffle, where a keyed deck restarts.
  public override int Next(int minValue, int maxValue)
  {
    if (_seed is not { } seed)
      return _inner.Next(minValue, maxValue);
    if (minValue == 0 || _keyed.Value is null)
      _keyed.Value = new Random(unchecked(seed * 7_919 + Dealt * 104_729));
    return _keyed.Value.Next(minValue, maxValue);
  }

  public override int Next() => _inner.Next();
  public override int Next(int maxValue) => _inner.Next(maxValue);
  public override long NextInt64() => _inner.NextInt64();
  public override long NextInt64(long maxValue) => _inner.NextInt64(maxValue);
  public override long NextInt64(long minValue, long maxValue) => _inner.NextInt64(minValue, maxValue);
  public override double NextDouble() => _inner.NextDouble();
  public override float NextSingle() => _inner.NextSingle();
  public override void NextBytes(byte[] buffer) => _inner.NextBytes(buffer);
  public override void NextBytes(Span<byte> buffer) => _inner.NextBytes(buffer);
  protected override double Sample() => _inner.NextDouble();

  public Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token) => Task.CompletedTask;

  public Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token)
  {
    var deals = commit.GetEvents().Count(e => e.Data is V1.HandDealt);
    if (deals > 0)
      Interlocked.Add(ref _dealt, deals);
    return Task.CompletedTask;
  }
}
