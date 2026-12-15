using System.Buffers.Binary;
using Hoss.Domain;
using Hoss.Features.QuickReactions;

namespace Hoss.Realtime;

/// <summary>
/// A bot at the table now and then answers a person's quick reaction (about one time in four): a modest 😅 to a
/// compliment or an apology, "Nice!" to "Well played", 🎉 back to 🎉; never a look, a 😅 or a nudge. The sender's partner
/// answers when it is a bot, else one of the bots. Deterministic: the same game, version, seat and reaction always get the
/// same answer, so tests can pin it and every screen shows the same.
/// </summary>
public static class BotReplies
{
  private static readonly Dictionary<string, string> Answers = new(StringComparer.Ordinal)
  {
    [QuickReactions.Nice] = QuickReactions.Phew,
    [QuickReactions.SorryPartner] = QuickReactions.Phew,
    [QuickReactions.Oops] = QuickReactions.Phew,
    [QuickReactions.WellPlayed] = QuickReactions.Nice,
    [QuickReactions.Party] = QuickReactions.Party,
  };

  public static BotReply? For(HossGame game, Seat from, string reaction)
  {
    if (!Answers.TryGetValue(reaction, out var answer)
        || game.Players.FirstOrDefault(p => p.Seat == from) is not { Bot: null }
        || game.Players.Where(p => p.Bot is not null && p.Seat != from).OrderBy(p => p.Seat.Number).ToList() is not { Count: > 0 } bots)
      return null;

    var seed = Seed(game.GameId.Value, game.Version, from.Number, QuickReactions.All.ToList().IndexOf(reaction));
    if (seed % 4 != 0)
      return null;

    var partner = bots.FirstOrDefault(b => b.Seat.Team == from.Team);
    var bot = partner ?? bots[(int)(seed / 4 % (uint)bots.Count)];
    return new BotReply(bot.Seat.Number, answer);
  }

  /// <summary>A stable hash of the moment (FNV-1a): the same on every machine and every run.</summary>
  private static uint Seed(int game, long version, int seat, int reaction)
  {
    var hash = 2166136261u;
    Span<byte> bytes = stackalloc byte[8];
    foreach (var value in (ReadOnlySpan<long>)[game, version, seat, reaction])
    {
      BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
      foreach (var b in bytes)
        hash = (hash ^ b) * 16777619u;
    }

    return hash;
  }
}
