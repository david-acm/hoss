namespace Hoss.Features.Bots;

/// <summary>
/// The <c>Bots</c> configuration section: how long a bot waits before it moves, so people can follow the
/// table. Dealing after a scored hand waits longer, so the hand summary can be read. 0 in the tests.
/// </summary>
public sealed class BotSettings
{
  public const string Section = "Bots";

  public TimeSpan MoveDelayMin { get; set; }

  public TimeSpan MoveDelayMax { get; set; }

  public TimeSpan? MoveDelay { get => null; set { } }

  public TimeSpan DealDelay { get; set; } = TimeSpan.FromSeconds(4);
}
