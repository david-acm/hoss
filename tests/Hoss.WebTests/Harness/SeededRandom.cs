namespace Hoss.WebTests.Harness;

/// <summary>
/// The tests' shuffle randomness: a <see cref="Random"/> that the fixture reseeds before every test, so a
/// test's deals are the same whichever tests ran before it. (Registered as an instance: Wolverine's
/// codegen refuses a factory-registered <c>Shuffler</c>.)
/// </summary>
public sealed class SeededRandom(int seed) : Random
{
  private Random _inner = new(seed);

  public void Reseed() => _inner = new Random(seed);

  public override int Next() => _inner.Next();
  public override int Next(int maxValue) => _inner.Next(maxValue);
  public override int Next(int minValue, int maxValue) => _inner.Next(minValue, maxValue);
  public override long NextInt64() => _inner.NextInt64();
  public override long NextInt64(long maxValue) => _inner.NextInt64(maxValue);
  public override long NextInt64(long minValue, long maxValue) => _inner.NextInt64(minValue, maxValue);
  public override double NextDouble() => _inner.NextDouble();
  public override float NextSingle() => _inner.NextSingle();
  public override void NextBytes(byte[] buffer) => _inner.NextBytes(buffer);
  public override void NextBytes(Span<byte> buffer) => _inner.NextBytes(buffer);
  protected override double Sample() => _inner.NextDouble();
}
