using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.DataRequests;

/// <summary>Removing a person's name from a game on request (stub).</summary>
public static class Redaction
{
  public const string Fallback = "Removed player";

  public static readonly TimeSpan Settled = TimeSpan.FromHours(1);

  public static string Placeholder(Seat seat, IEnumerable<string> othersAtTheTable) => throw new NotImplementedException();

  public static SeatedPlayer? PersonNamed(HossGame game, string name) => throw new NotImplementedException();

  public static bool IsJoinOf(object data, PlayerId player) => throw new NotImplementedException();

  public static V1.PlayerJoined Mask(V1.PlayerJoined joined, string? placeholder) => throw new NotImplementedException();

  public static V2.PlayerJoinedV2 Mask(V2.PlayerJoinedV2 joined, string? placeholder) => throw new NotImplementedException();

  public static bool StillInPlay(HossGame game, DateTimeOffset lastChange, DateTimeOffset now) => throw new NotImplementedException();
}
