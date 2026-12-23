namespace Hoss.Telemetry;

/// <summary>
/// The visit (<see cref="Features.Usage.Visit"/>) of the request being handled, flowing with its async work: the host sets
/// it from the <c>X-Hoss-Visit</c> header for the whole request, so the milestone lines its commit writes belong to that
/// visit. Work no request started (a bot's turn, a push) has none. The telemetry's log processor stamps it on the lines
/// as <c>VisitId</c> (docs/telemetry.md).
/// </summary>
public static class VisitScope
{
  private static readonly AsyncLocal<Guid?> Visit = new();

  /// <summary>The visit of the work running now, or null.</summary>
  public static Guid? Current => Visit.Value;

  /// <summary>The device (<see cref="Features.Usage.Device"/>) of the work running now, or null.</summary>
  public static Guid? CurrentDevice => throw new NotImplementedException();

  /// <summary>Runs what follows in <paramref name="visit"/> and <paramref name="device"/> until the result is disposed.</summary>
  public static IDisposable Begin(Guid? visit, Guid? device) => throw new NotImplementedException();

  /// <summary>Runs what follows in <paramref name="visit"/> until the result is disposed, then restores the one before.</summary>
  public static IDisposable Begin(Guid? visit)
  {
    var before = Visit.Value;
    Visit.Value = visit;
    return new Restore(before);
  }

  private sealed class Restore(Guid? before) : IDisposable
  {
    public void Dispose() => Visit.Value = before;
  }
}
