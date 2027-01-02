namespace Hoss.Ui;

/// <summary>
/// Whether this visit's player has said they know how to play, or has left or finished the first game (Pages/Learn), so the
/// landing page stops sending them there. For the visit only: the device keeps nothing about it, and once the player has a name
/// (<see cref="PlayerMemory.NameKey"/>) they are not new any more.
/// </summary>
public sealed class FirstVisit
{
  public bool KnowsHow { get; set; }
}
