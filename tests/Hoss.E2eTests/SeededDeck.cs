namespace Hoss.E2eTests;

/// <summary>
/// The E2E host's shuffle randomness (#122): every shuffle starts again from <see cref="Seed"/>, so every deal is the
/// same deck whichever tests ran before and whatever bot tables are still playing. (The integration tests reseed before
/// each test instead; the E2E collection has no per-test hook, and its bot games deal in the background.) Bots still
/// choose by the game's random code, so a bot's bid can differ from run to run.
/// </summary>
public sealed class SeededDeck : Random
{
  public const int Seed = 2026;

  // Random.Shuffle draws Next(i, n) for i = 0, 1, ...: Next(0, n) starts a shuffle. Per thread, so two deals shuffled at
  // once each draw their whole deck from their own stream.
  private readonly ThreadLocal<Random> _stream = new(() => new Random(Seed));

  public override int Next(int minValue, int maxValue)
  {
    if (minValue == 0)
      _stream.Value = new Random(Seed);
    return _stream.Value!.Next(minValue, maxValue);
  }

  public override int Next() => _stream.Value!.Next();
  public override int Next(int maxValue) => _stream.Value!.Next(maxValue);
  public override long NextInt64() => _stream.Value!.NextInt64();
  public override long NextInt64(long maxValue) => _stream.Value!.NextInt64(maxValue);
  public override long NextInt64(long minValue, long maxValue) => _stream.Value!.NextInt64(minValue, maxValue);
  public override double NextDouble() => _stream.Value!.NextDouble();
  public override float NextSingle() => _stream.Value!.NextSingle();
  public override void NextBytes(byte[] buffer) => _stream.Value!.NextBytes(buffer);
  public override void NextBytes(Span<byte> buffer) => _stream.Value!.NextBytes(buffer);
  protected override double Sample() => _stream.Value!.NextDouble();
}
