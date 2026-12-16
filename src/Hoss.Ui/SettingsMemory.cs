using System.Text.Json;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// The Sound, Vibration and Music choices this device made (localStorage, as <see cref="BotLevelMemory"/> keeps the bot
/// level): <c>{"sound":false,"vibration":true,"music":true}</c>. Nothing stored means the defaults (Sound, Vibration
/// and Music on); a value stored before Music existed has no <c>music</c>, so Music takes its default (on), while a
/// stored <c>"music":false</c> keeps it off. Guided and Reactions are
/// not kept. Best effort: without storage (private mode, a host without it) nothing is remembered.
/// </summary>
public sealed class SettingsMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-settings";

  /// <summary>The stored choices (each null when not stored), or null when nothing this build reads is stored.</summary>
  public sealed record Stored(bool? Sound, bool? Vibration, bool? Music = null);

  public async Task<Stored?> RecallAsync()
  {
    try
    {
      var json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
      return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<Stored>(json, JsonSerializerOptions.Web);
    }
    catch (JsonException)
    {
      return null;   // not ours: the defaults
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }
  }

  public async Task RememberAsync(bool sound, bool vibration, bool music)
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(new Stored(sound, vibration, music), JsonSerializerOptions.Web));
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage: the choice holds for this visit only
    }
  }
}
