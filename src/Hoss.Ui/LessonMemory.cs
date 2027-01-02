using System.Text.Json;
using System.Text.Json.Serialization;
using Hoss.Ui.FirstGame;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>A step of a mission that asked for a tap: its place among the steps, or among an answer's own.</summary>
public readonly record struct LessonStop(int At, int Answer = 0, int? Aside = null);

/// <summary>The mission under way: the step it waits at, and the things tapped before it, for BACK.</summary>
/// <param name="Shape">The mission as it was then (<see cref="FirstGameMission.Shape"/>).</param>
public sealed record LessonOpen(string Shape, LessonStop Now, IReadOnlyList<LessonStop> Past);

/// <summary>How far this device's learner is: what is kept is where they stand, and nothing about who they are.</summary>
public sealed record LessonPlace
{
  /// <summary>
  /// The missions done, by name (<see cref="FirstGameMission.Name"/>): a mission added, moved or taken out later leaves the learner
  /// past the last one they finished, where a count would put them on another.
  /// </summary>
  [JsonPropertyName("done")]
  public IReadOnlyList<string> Finished { get; init; } = [];

  /// <summary>How many of this version's missions are behind them, 0 to 5: they open in order, so all up to the last one finished.</summary>
  [JsonIgnore]
  public int Done
  {
    get => FirstGameScript.Missions.LastOrDefault(m => Finished.Contains(m.Name))?.Number ?? 0;
    init => Finished = [.. FirstGameScript.Missions.Take(value).Select(m => m.Name)];
  }

  /// <summary>They opened with the K♦, so the A♦ is the card they keep for later.</summary>
  public bool KingFirst { get; init; }

  /// <summary>They came as a new player and haven't left the lesson by their own choice: the landing page brings them back here.</summary>
  public bool Back { get; init; }

  public LessonOpen? Open { get; init; }

  [JsonIgnore]
  public bool AllDone => Done == FirstGameScript.Missions.Count;

  /// <summary>How the first trick went (<see cref="KingFirst"/>).</summary>
  [JsonIgnore]
  public FirstGameTake First => KingFirst ? FirstGameTake.KingFirst : FirstGameTake.Written;

  [JsonIgnore]
  public IReadOnlyList<FirstGameMission> Missions => FirstGameScript.MissionsAfter(First);

  /// <summary>The place as this version can open it: a mission that has changed since starts over, and what makes no sense is dropped.</summary>
  public LessonPlace? Known()
  {
    if (Finished is null)
      return null;
    return Open is { Shape: var shape, Now: var now, Past: { } past } && !AllDone && Missions[Done] is var mission && shape == mission.Shape
      && past.Count <= 2 * mission.Steps.Count && past.Append(now).All(stop => mission.StepAt(stop)?.Tap is not null) ? this : this with { Open = null };
  }

  /// <summary>
  /// This place with what another tab has saved since: the missions done never go down, and once the landing page is told to stop
  /// bringing them back, it stays told. With as many done, the step under way is this one's, if it has one.
  /// </summary>
  public LessonPlace With(LessonPlace? saved) => saved is null
    ? this
    : (saved.Done > Done || (saved.Done == Done && Open is null) ? saved : this) with { Back = Back && saved.Back };
}

/// <summary>
/// Where the learner is on the mission path (Pages/Learn), on this device only (localStorage <see cref="StorageKey"/>, as
/// <see cref="BotLevelMemory"/> keeps the bot level). Best effort: without storage the lesson starts over at the next visit.
/// </summary>
public sealed class LessonMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-lesson";

  /// <summary>The place on this device, or null before the first trick is won (or when storage holds nothing this build knows).</summary>
  public async Task<LessonPlace?> RecallAsync()
  {
    try
    {
      var stored = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
      return string.IsNullOrWhiteSpace(stored) ? null : JsonSerializer.Deserialize<LessonPlace>(stored, JsonSerializerOptions.Web)?.Known();
    }
    catch (Exception ex) when (ex is JsonException or JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }
  }

  /// <summary>Keeps <paramref name="place"/>, and answers what is kept: another tab may have gone further (<see cref="LessonPlace.With"/>).</summary>
  public async Task<LessonPlace> RememberAsync(LessonPlace place)
  {
    var kept = place.With(await RecallAsync());
    await WriteAsync(kept);
    return kept;
  }

  /// <summary>They took a seat in a real game, so they aren't new any more: the landing page no longer brings them back here.</summary>
  public async Task SatDownAsync()
  {
    if (await RecallAsync() is { Back: true } place)
      await WriteAsync(place with { Back = false });
  }

  private async Task WriteAsync(LessonPlace place)
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(place, JsonSerializerOptions.Web));
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage (private mode, a host without it): nothing is remembered
    }
  }
}
