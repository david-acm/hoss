namespace Hoss.Ui.Table;

/// <summary>A reaction on screen since <paramref name="Since"/>; <paramref name="Id"/> keys its element.</summary>
public sealed record ShownReaction(long Id, Reaction Reaction, DateTimeOffset Since)
{
  /// <summary>Past its hold: fading out.</summary>
  public bool Leaving(DateTimeOffset now) => now - Since >= ReactionStage.Hold;
}

/// <summary>
/// What is on screen over time: one bubble per seat (a newer one replaces it), one centre burst, and while a burst
/// holds the seats stay quiet. Each holds <see cref="Hold"/>, then fades for <see cref="Fade"/> and is gone. Times are
/// passed in, so this is pure.
/// </summary>
public sealed class ReactionStage
{
  public static readonly TimeSpan Hold = TimeSpan.FromMilliseconds(1200);
  public static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(350);

  /// <summary>The last word each seat said (<see cref="Reactions.CentreKey"/> for the centre).</summary>
  public IReadOnlyDictionary<int, string> LastSaid => throw new NotImplementedException();

  /// <summary>Puts <paramref name="reactions"/> on stage at <paramref name="now"/>; returns what shows.</summary>
  public IReadOnlyList<ShownReaction> Add(IEnumerable<Reaction> reactions, DateTimeOffset now) => throw new NotImplementedException();

  /// <summary>What shows at <paramref name="now"/> (gone ones dropped).</summary>
  public IReadOnlyList<ShownReaction> At(DateTimeOffset now) => throw new NotImplementedException();

  /// <summary>When the stage next changes by itself (a bubble starts fading or goes), or null when it is empty.</summary>
  public DateTimeOffset? NextChange(DateTimeOffset now) => throw new NotImplementedException();
}
