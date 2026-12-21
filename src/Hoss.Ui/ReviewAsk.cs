using Hoss.Features.GetFeatures;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>When the App Store rating prompt may be asked for (#303): stub until the green commit.</summary>
public sealed class ReviewAsk(Func<Task>? review, IJSRuntime js, TimeProvider clock, FeatureFlags flags)
{
  private readonly object?[] _ = [review, js, clock, flags];

  public const string StorageKey = "hoss-rating";

  /// <summary>The host can show the system's rating prompt (the iOS app); the web cannot.</summary>
  public bool Available => throw new NotImplementedException();

  /// <summary>A game finished on this device, as a seated player saw it; counted once per game.</summary>
  public Task GameFinishedAsync(int gameId) => throw new NotImplementedException();

  /// <summary>The game-won screen is up and its celebration (if any) is over.</summary>
  public Task<bool> AfterWonGameAsync() => throw new NotImplementedException();

  /// <summary>The summary of a hand this player's team made a Hoss (or Double Hoss) bid on is open.</summary>
  public Task<bool> AfterMadeHossAsync() => throw new NotImplementedException();
}
