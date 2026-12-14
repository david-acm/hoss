namespace Hoss.WebTests.AppApi;

public sealed record AppApiBreak(string Request, string Problem);

/// <summary>The App API compatibility check (stub).</summary>
public static class AppApiCompatibility
{
  public static IReadOnlyList<AppApiBreak> Check(AppApiContract app, ServerApi server) => throw new NotImplementedException();

  public static AppApiVerdict Judge(IReadOnlyList<AppApiBreak> breaks, AppApiSwitch enforcement, string baseline) =>
    throw new NotImplementedException();
}

public sealed record AppApiVerdict(bool Fails, string Report);

public enum AppApiSwitch
{
  Off,
  On,
}

public static class AppApiSwitchFile
{
  public static AppApiSwitch Parse(string text) => throw new NotImplementedException();
}
