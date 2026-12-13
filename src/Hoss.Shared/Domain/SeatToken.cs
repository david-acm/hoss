using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Hoss.Domain;

/// <summary>
/// The secret that proves a caller sits in a seat (docs/decisions/0005-seat-tokens.md). The person who takes a
/// seat gets the token once, in the join response; the stream keeps only its SHA-256 hash (the server's
/// <c>SeatedPlayer.SeatTokenHash</c>, checked by <c>SeatedPlayer.Proves</c>), and every seat move and the hand-revealing
/// read send it back in the <see cref="Header"/> header.
/// </summary>
public static class SeatToken
{
  public const string Header = "X-Hoss-Seat";

  /// <summary>A fresh token: 128 cryptographically random bits, base64url. Endpoints call this; deciders get the hash.</summary>
  public static string New() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));

  public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
