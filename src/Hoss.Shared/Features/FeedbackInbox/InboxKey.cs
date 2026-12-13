using System.Security.Cryptography;
using System.Text;

namespace Hoss.Features.FeedbackInbox;

/// <summary>
/// The owner's key to the feedback inbox (<c>Feedback:InboxKey</c>, a Container App secret in Azure). There is no login:
/// whoever holds the key reads the notes. A key shorter than <see cref="MinLength"/> (or none) turns the inbox off.
/// The key travels in the <see cref="Header"/> header, never in a URL, so it lands in no request log.
/// </summary>
public static class InboxKey
{
  public const string Header = "X-Hoss-Inbox-Key";

  /// <summary>The shortest key that switches the inbox on; <c>openssl rand -base64 48</c> gives 64 characters.</summary>
  public const int MinLength = 32;

  /// <summary>Whether a key is configured at all: unset, blank or too short is off.</summary>
  public static bool IsOn(string? configured) => configured?.Trim().Length >= MinLength;

  /// <summary>
  /// Whether <paramref name="given"/> opens the inbox. Both sides are hashed first and the hashes compared in constant
  /// time, so neither the content nor the length of the configured key shows in how long a wrong guess takes.
  /// </summary>
  public static bool Opens(string? configured, string? given) =>
    IsOn(configured) && !string.IsNullOrEmpty(given)
    && CryptographicOperations.FixedTimeEquals(Hash(configured!.Trim()), Hash(given.Trim()));

  private static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));
}
