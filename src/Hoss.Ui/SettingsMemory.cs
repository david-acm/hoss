using System.Text.Json;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// The Sound and Vibration choices this device made (localStorage, as <see cref="BotLevelMemory"/> keeps the bot
/// level): <c>{"sound":false,"vibration":true}</c>. Nothing stored means the defaults (both on). Guided and Reactions
/// are not kept. Best effort: without storage (private mode, a host without it) nothing is remembered.
/// </summary>
public sealed class SettingsMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-settings";

  /// <summary>The stored choices (each null when not stored), or null when nothing this build reads is stored.</summary>
  public sealed record Stored(bool? Sound, bool? Vibration);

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

  public async Task RememberAsync(bool sound, bool vibration)
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(new Stored(sound, vibration), JsonSerializerOptions.Web));
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage: the choice holds for this visit only
    }
  }
}
