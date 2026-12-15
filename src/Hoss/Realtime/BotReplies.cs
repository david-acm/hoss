using Hoss.Domain;
using Hoss.Features.QuickReactions;

namespace Hoss.Realtime;

/// <summary>
/// A bot at the table now and then answers a person's quick reaction (about one time in four): a modest 😅 to a
/// compliment or an apology, "Nice!" to "Well played", 🎉 back to 🎉. Deterministic: the same game, version, seat and
/// reaction always get the same answer, so tests can pin it and every screen shows the same.
/// </summary>
public static class BotReplies
{
  public static BotReply? For(HossGame game, Seat from, string reaction) => throw new NotImplementedException();
}
