namespace Hoss.Telemetry;

public static class VisitScope
{
  public static Guid? Current => null;

  public static IDisposable Begin(Guid? visit) => throw new NotImplementedException();
}
