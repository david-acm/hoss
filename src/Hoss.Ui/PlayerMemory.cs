namespace Hoss.Ui;

/// <summary>How this device last came into a game (stub).</summary>
public enum WayIn
{
  Bots,
  Friends,
  Joined,
}

/// <summary>Stub: the name and the way in this device played under last.</summary>
public sealed class PlayerMemory
{
  public const string NameKey = "hoss-name";
  public const string WayInKey = "hoss-way-in";

  public Task<string?> RecallNameAsync() => throw new NotImplementedException();

  public Task<WayIn?> RecallWayInAsync() => throw new NotImplementedException();

  public Task RememberAsync(string name, WayIn way) => throw new NotImplementedException();
}
