namespace Hoss.Features.Usage;

/// <summary>
/// The device id: a random <see cref="Guid"/> the UI makes the first time it runs on a browser or in the iOS app, keeps
/// in local storage (<c>hoss-device</c>, <c>PlayerMemory.DeviceKey</c>) and sends in <see cref="Header"/>, so the
/// telemetry can count distinct devices a day (Application Insights' <c>user_Id</c>). Never derived from anything about
/// the player or the device; clearing the site's data or removing the app makes a new one (docs/telemetry.md#devices).
/// </summary>
public static class Device
{
  /// <summary>The request header that carries the device id.</summary>
  public const string Header = "X-Hoss-Device";

  /// <summary>The device id in <paramref name="value"/>, or null when it is missing or not a non-empty GUID.</summary>
  public static Guid? Parse(string? value) =>
    Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
}
