using Hoss.Features.Usage;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>How this device last came into a game: the value of <see cref="PlayerMemory.WayInKey"/>.</summary>
public enum WayIn
{
  /// <summary>PLAY WITH BOTS (or LEARN TO PLAY, a bot table too).</summary>
  Bots,

  /// <summary>PLAY WITH FRIENDS: a new table, opened by this device.</summary>
  Friends,

  /// <summary>Sat down at someone else's table, from a code or an invite link.</summary>
  Joined,
}

/// <summary>
/// What this device remembers about how its player plays (localStorage, as <see cref="BotLevelMemory"/> keeps the bot
/// level; owner, landing 2 and 3 of 5): the name it last sat down under (<see cref="NameKey"/>), which the landing page
/// and the lobby put in their name field, still editable; and its last way in (<see cref="WayInKey"/>: one word,
/// <c>bots</c>, <c>friends</c> or <c>joined</c>), which <c>Layout/VisitKeeper</c> reports once a visit as a
/// <c>LastWay*</c> usage event. Both are written each time this device takes a seat. And its random device id
/// (<see cref="DeviceKey"/>, <see cref="Features.Usage.Device"/>), made the first time a visit starts and sent with every call
/// so the telemetry can count devices. Best effort: without storage nothing is remembered and no device id is sent.
/// </summary>
public sealed class PlayerMemory(IJSRuntime js)
{
  public const string NameKey = "hoss-name";
  public const string WayInKey = "hoss-way-in";
  public const string DeviceKey = "hoss-device";

  /// <summary>This device's random id (<see cref="Features.Usage.Device"/>), made and kept the first time; null without storage.</summary>
  public async Task<Guid?> RecallDeviceAsync()
  {
    if (Device.Parse(await ReadAsync(DeviceKey)) is { } kept)
      return kept;
    var made = Guid.NewGuid();
    return await TryWriteAsync(DeviceKey, made.ToString()) ? made : null;
  }

  /// <summary>The name this device last played under, or null.</summary>
  public async Task<string?> RecallNameAsync() => await ReadAsync(NameKey) is { } name && !string.IsNullOrWhiteSpace(name) ? name : null;

  /// <summary>How this device came in last time, or null the first time (or for anything this build does not know).</summary>
  public async Task<WayIn?> RecallWayInAsync() =>
    await ReadAsync(WayInKey) is { } stored && Enum.TryParse<WayIn>(stored, ignoreCase: true, out var way)
      && Enum.IsDefined(way) && stored == Word(way)
      ? way
      : null;

  /// <summary>This device took a seat under <paramref name="name"/>, by <paramref name="way"/>.</summary>
  public async Task RememberAsync(string name, WayIn way)
  {
    if (!string.IsNullOrWhiteSpace(name))
      await WriteAsync(NameKey, name.Trim());
    await WriteAsync(WayInKey, Word(way));
  }

  /// <summary>The player changed the name this device greets (the landing page's greeting); a blank one is not kept.</summary>
  public async Task RememberNameAsync(string name)
  {
    if (!string.IsNullOrWhiteSpace(name))
      await WriteAsync(NameKey, name.Trim());
  }

  private static string Word(WayIn way) => way.ToString().ToLowerInvariant();

  private async Task<string?> ReadAsync(string key)
  {
    try
    {
      return await js.InvokeAsync<string?>("localStorage.getItem", key);
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }
  }

  private Task WriteAsync(string key, string value) => TryWriteAsync(key, value);

  private async Task<bool> TryWriteAsync(string key, string value)
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", key, value);
      return true;
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return false;   // no storage (private mode, a host without it): nothing is remembered
    }
  }
}
