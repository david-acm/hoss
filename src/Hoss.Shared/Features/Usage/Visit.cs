namespace Hoss.Features.Usage;

/// <summary>
/// The per-visit id: a random <see cref="Guid"/> the UI makes when a page loads (a Blazor circuit) or the iOS app starts,
/// never derived from anything about the player, never stored on the device. Every API call carries it in
/// <see cref="Header"/>; the server puts it on the request's telemetry and its milestone lines, and on feedback and
/// usage events (docs/telemetry.md). A new visit gets a new id.
/// </summary>
public static class Visit
{
  /// <summary>The request header that carries the visit id.</summary>
  public const string Header = "X-Hoss-Visit";

  /// <summary>The visit id in <paramref name="value"/>, or null when it is missing or not a non-empty GUID.</summary>
  public static Guid? Parse(string? value) =>
    Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
}
