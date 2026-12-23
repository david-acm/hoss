namespace Hoss.Telemetry;

/// <summary>
/// The visit (<see cref="Features.Usage.Visit"/>) and the device (<see cref="Features.Usage.Device"/>) of the request being
/// handled, flowing with its async work: the host sets them from the <c>X-Hoss-Visit</c> and <c>X-Hoss-Device</c> headers
/// for the whole request, so the milestone lines its commit writes belong to that visit and device. Work no request
/// started (a bot's turn, a push) has neither. The telemetry's log processor stamps them on the lines as <c>VisitId</c>
/// and <c>enduser.pseudo.id</c> (docs/telemetry.md).
/// </summary>
public static class VisitScope
{
  private static readonly AsyncLocal<(Guid? Visit, Guid? Device)> Scope = new();

  /// <summary>The visit of the work running now, or null.</summary>
  public static Guid? Current => Scope.Value.Visit;

  /// <summary>The device of the work running now, or null.</summary>
  public static Guid? CurrentDevice => Scope.Value.Device;

  /// <summary>Runs what follows in <paramref name="visit"/>, with no device, until the result is disposed.</summary>
  public static IDisposable Begin(Guid? visit) => Begin(visit, null);

  /// <summary>
  /// Runs what follows in <paramref name="visit"/> from <paramref name="device"/> until the result is disposed, then
  /// restores the ones before.
  /// </summary>
  public static IDisposable Begin(Guid? visit, Guid? device)
  {
    var before = Scope.Value;
    Scope.Value = (visit, device);
    return new Restore(before);
  }

  private sealed class Restore((Guid? Visit, Guid? Device) before) : IDisposable
  {
    public void Dispose() => Scope.Value = before;
  }
}
