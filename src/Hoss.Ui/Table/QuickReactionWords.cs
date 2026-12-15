using Hoss.Features.QuickReactions;

namespace Hoss.Ui.Table;

/// <summary>
/// The eight quick reactions (the QuickReactions feature flag) as the fan and the bubble show them: each id of
/// <see cref="QuickReactions.All"/> with its shout and the mood its bubble is drawn in. An emoji alone carries the words a
/// screen reader says for it.
/// </summary>
public static class QuickReactionWords
{
  private static readonly Dictionary<string, (Shout Shout, ReactionMood Mood)> Words = new(StringComparer.Ordinal)
  {
    [QuickReactions.Nice] = ("Nice!", ReactionMood.Cheer),
    [QuickReactions.SorryPartner] = ("Sorry, partner", ReactionMood.Groan),
    [QuickReactions.WellPlayed] = ("Well played", ReactionMood.Cheer),
    [QuickReactions.Oops] = ("Oops", ReactionMood.Groan),
    [QuickReactions.Eyes] = (Shout.Only("👀", "Watching!"), ReactionMood.Tease),
    [QuickReactions.Phew] = (Shout.Only("😅", "Phew!"), ReactionMood.Groan),
    [QuickReactions.Party] = (Shout.Only("🎉", "Hooray!"), ReactionMood.Cheer),
    [QuickReactions.YourTurn] = ("Your turn!", ReactionMood.Tease),
  };

  /// <summary>The shout for a reaction id (null for an id this build does not know: a newer server's, shown as nothing).</summary>
  public static Shout? ShoutOf(string reaction) => Words.TryGetValue(reaction, out var said) ? said.Shout : null;

  /// <summary>The reaction a seat said, ready for the stage; null for an id this build does not know.</summary>
  public static Reaction? For(int seat, string reaction) =>
    Words.TryGetValue(reaction, out var said) ? new Reaction(ReactionKind.Quick, seat, said.Mood, said.Shout) : null;
}
