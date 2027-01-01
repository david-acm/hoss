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
  /// <summary>The missions done, 0 to 5, in order.</summary>
  public int Done { get; init; }

  /// <summary>They opened with the K♦, so the A♦ is the card they keep for later.</summary>
  public bool KingFirst { get; init; }

  /// <summary>They came as a new player and haven't left the lesson by their own choice: the landing page brings them back here.</summary>
  public bool Back { get; init; }

  public LessonOpen? Open { get; init; }

  [JsonIgnore]
  public bool AllDone => Done == FirstGameScript.Missions.Count;

  [JsonIgnore]
  public IReadOnlyList<FirstGameMission> Missions => FirstGameScript.MissionsAfter(KingFirst ? FirstGameTake.KingFirst : FirstGameTake.Written);

  /// <summary>The place as this version can open it: a mission that has changed since starts over, and what makes no sense is dropped.</summary>
  public LessonPlace? Known()
  {
    if (Done < 0 || Done > FirstGameScript.Missions.Count)
      return null;
    return Open is { Shape: var shape, Now: var now, Past: { } past } && !AllDone && Missions[Done] is var mission && shape == mission.Shape
      && past.Count <= 2 * mission.Steps.Count && past.Append(now).All(stop => mission.StepAt(stop)?.Tap is not null) ? this : this with { Open = null };
  }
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

  public async Task RememberAsync(LessonPlace place)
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
