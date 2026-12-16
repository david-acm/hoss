using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// The Sound, Vibration and Music choices this device made, and the language the player picked (localStorage, as
/// <see cref="BotLevelMemory"/> keeps the bot level): <c>{"sound":false,"vibration":true,"music":true,"language":"es"}</c>.
/// Nothing stored means the defaults (Sound, Vibration and Music on; the device's language); a value stored before Music
/// existed has no <c>music</c>, so Music takes its default (on), while a stored <c>"music":false</c> keeps it off. The
/// language is written only once the player picks one in Settings (with the Spanish flag on): a language that was only
/// detected stores nothing. Each write keeps what the other kind of write stored. Guided and Reactions are not kept.
/// Best effort: without storage (private mode, a host without it) nothing is remembered.
/// </summary>
public sealed class SettingsMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-settings";

  private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
  {
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
  };

  private Stored? _last;
  private bool _read;

  /// <summary>The stored choices (each null when not stored), or null when nothing this build reads is stored.</summary>
  public sealed record Stored(bool? Sound, bool? Vibration, bool? Music = null, string? Language = null);

  public async Task<Stored?> RecallAsync()
  {
    _last = await ReadAsync();
    _read = true;
    return _last;
  }

  public async Task RememberAsync(bool sound, bool vibration, bool music) =>
    await WriteAsync(await LastAsync() with { Sound = sound, Vibration = vibration, Music = music });

  /// <summary>The language the player picked ("en", "es").</summary>
  public async Task RememberLanguageAsync(string tag) =>
    await WriteAsync(await LastAsync() with { Language = tag });

  private async Task<Stored> LastAsync()
  {
    if (!_read)
      await RecallAsync();
    return _last ?? new Stored(null, null);
  }

  private async Task<Stored?> ReadAsync()
  {
    try
    {
      var json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
      return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<Stored>(json, Json);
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

  private async Task WriteAsync(Stored stored)
  {
    _last = stored;
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(stored, Json));
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage: the choice holds for this visit only
    }
  }
}
