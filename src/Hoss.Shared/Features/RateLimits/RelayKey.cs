namespace Hoss.Features.RateLimits;

/// <summary>
/// Marks the web pages' own API calls (docs/decisions/0011-rate-limits.md). A page's <c>GameSession</c> runs inside the
/// web host and calls the API through the public address, so those calls all come from the host's own address, not
/// the player's; per-client limits would count every web player as one client. The web host makes one key per process
/// and its sessions send it in <see cref="Header"/>; a call that proves it skips the per-client limits (the overall
/// caps still count it). The iOS app has no key: its calls come from the device, so they are counted per client.
/// </summary>
public sealed class RelayKey(string value)
{
  /// <summary>The request header that carries the key.</summary>
  public const string Header = "X-Hoss-Relay";

  /// <summary>The key's value, sent by this process's own sessions.</summary>
  public string Value { get; } = value;

  /// <summary>A fresh key: 256 cryptographically random bits, base64url.</summary>
  public static RelayKey New() => throw new NotImplementedException();

  /// <summary>Whether <paramref name="sent"/> is this key (compared in constant time).</summary>
  public bool Proves(string? sent) => throw new NotImplementedException();
}
