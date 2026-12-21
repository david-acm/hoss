using System.Globalization;
using System.Text.Json;
using Hoss.Features.GetFeatures;
using Hoss.Features.Usage;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// When the App Store rating prompt is asked for (issue 303). A host that can show the system's prompt (the iOS app) passes
/// its prompt through <c>AddHossUi</c>'s <c>review:</c> hook; the web passes nothing, so nothing is ever
/// asked, read or written there. With the <c>RatingPrompt</c> flag on, the prompt is asked for only at a happy moment
/// (<see cref="AfterWonGameAsync"/>, <see cref="AfterMadeHossAsync"/>), once this device has finished at least
/// <see cref="GamesNeeded"/> games (<see cref="GameFinishedAsync"/>), and not within <see cref="DaysBetweenAsks"/> days of
/// the last ask. What this device remembers is localStorage <see cref="StorageKey"/>: how many games it finished, the
/// codes of the last few counted (so none counts twice), and the device-local date of the last ask. Best effort: without
/// storage nothing is counted and nothing is asked.
/// </summary>
public sealed class ReviewAsk(ReviewHook host, IJSRuntime js, TimeProvider clock, FeatureFlags flags, GameSession session)
{
  public const string StorageKey = "hoss-rating";

  /// <summary>Games this device must have finished before it may be asked.</summary>
  public const int GamesNeeded = 2;

  /// <summary>Days since the last ask before another (Apple itself shows its prompt at most 3 times a year).</summary>
  public const int DaysBetweenAsks = 30;

  /// <summary>How many counted game codes are kept, to count each finished game once.</summary>
  private const int Remembered = 20;

  /// <summary>The host can show the system's rating prompt (the iOS app); the web cannot.</summary>
  public bool Available => host.Show is not null;

  private bool On => host.Show is not null && flags.IsOn(HossFeatures.RatingPrompt);

  /// <summary>What the device keeps: games finished, the codes of the last few counted, and the last ask's date.</summary>
  private sealed record Stored(int Finished = 0, IReadOnlyList<int>? Games = null, string? Asked = null);

  // The record as last read or written, for this circuit: the device's storage is read once.
  private Stored? _known;

  /// <summary>A game finished on this device, as a seated player saw it; counted once per game.</summary>
  public async Task GameFinishedAsync(int gameId)
  {
    if (!On || await ReadAsync() is not { } stored || stored.Games?.Contains(gameId) == true)
      return;
    await WriteAsync(stored with
    {
      Finished = stored.Finished + 1,
      Games = [.. (stored.Games ?? []).TakeLast(Remembered - 1), gameId],
    });
  }

  /// <summary>The game-won screen is up and its celebration (if any) is over.</summary>
  public Task<bool> AfterWonGameAsync() => AskIfDueAsync();

  /// <summary>The summary of a hand this player's team made a Hoss (or Double Hoss) bid on is open.</summary>
  public Task<bool> AfterMadeHossAsync() => AskIfDueAsync();

  private async Task<bool> AskIfDueAsync()
  {
    if (!On || await ReadAsync() is not { } stored || stored.Finished < GamesNeeded)
      return false;
    var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
    if (stored.Asked is { } asked && DateOnly.TryParseExact(asked, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var last)
        && today.DayNumber - last.DayNumber < DaysBetweenAsks)
      return false;
    // Kept before asking, so a prompt that fails or a page that reloads meanwhile never asks twice.
    if (!await WriteAsync(stored with { Asked = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }))
      return false;
    try
    {
      await host.Show!();
    }
    catch (Exception e) when (e is not OutOfMemoryException)
    {
      // The host could not show the prompt; the game goes on.
    }
    await session.SendUsageAsync(UsageEvent.RatingAsked);
    return true;
  }

  /// <summary>The device's record, an empty one when nothing is stored, or null when storage can't be read.</summary>
  private async Task<Stored?> ReadAsync()
  {
    if (_known is not null)
      return _known;
    string? text;
    try
    {
      text = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }

    if (string.IsNullOrWhiteSpace(text))
      return _known = new Stored();
    try
    {
      return _known = JsonSerializer.Deserialize<Stored>(text, JsonSerializerOptions.Web) ?? new Stored();
    }
    catch (JsonException)
    {
      return _known = new Stored();
    }
  }

  private async Task<bool> WriteAsync(Stored stored)
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(stored, JsonSerializerOptions.Web));
      _known = stored;
      return true;
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return false;   // no storage (private mode, a host without it): nothing is remembered
    }
  }
}

/// <summary>The host's rating prompt (<c>AddHossUi</c>'s <c>review:</c> hook), or none on the web.</summary>
public sealed class ReviewHook(Func<Task>? show = null)
{
  /// <summary>Shows the system's rating prompt; null on a host that has none (the web).</summary>
  public Func<Task>? Show { get; set; } = show;
}
