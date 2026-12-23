using Hoss.Features.QuickReactions;

namespace Hoss.Ui.Table;

/// <summary>
/// The quick reactions (the QuickReactions feature flag) as the fan and the bubble show them: each id of
/// <see cref="QuickReactions.All"/> with its shout and the mood its bubble is drawn in. An emoji alone carries the words a
/// screen reader says for it. The classic table reactions (issue 370) are English idioms the issue asks not to translate:
/// <see cref="EnglishOnly"/>.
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
    [QuickReactions.JiminyChristmas] = ("Jiminy Christmas!", ReactionMood.Wow),
    [QuickReactions.GoodNightNurse] = ("Good night nurse!", ReactionMood.Wow),
    [QuickReactions.ForPetesSake] = ("For Pete's sake!", ReactionMood.Groan),
    [QuickReactions.BlessYourHeart] = ("Bless your heart.", ReactionMood.Tease),
  };

  /// <summary>
  /// The reactions with no words in Spanish, in the fan's order: a Spanish fan leaves them out, and one said at the table
  /// shows in the English that was said.
  /// </summary>
  public static IReadOnlyList<string> EnglishOnly { get; } =
    [.. QuickReactions.All.Where(id => !SpanishShouts.Quick.ContainsKey(id))];

  /// <summary>The reactions a fan in this language offers, in the fan's order.</summary>
  public static IReadOnlyList<string> Offered(Text.Language language) =>
    language == Text.Language.Spanish ? [.. QuickReactions.All.Except(EnglishOnly)] : QuickReactions.All;

  /// <summary>The shout for a reaction id (null for an id this build does not know: a newer server's, shown as nothing).</summary>
  public static Shout? ShoutOf(string reaction, Text.Language language = Text.Language.English) =>
    Words.TryGetValue(reaction, out var said) ? In(reaction, said.Shout, language) : null;

  /// <summary>The reaction a seat said, ready for the stage; null for an id this build does not know.</summary>
  public static Reaction? For(int seat, string reaction, Text.Language language = Text.Language.English) =>
    Words.TryGetValue(reaction, out var said) ? new Reaction(ReactionKind.Quick, seat, said.Mood, In(reaction, said.Shout, language)) : null;

  // At a Spanish table an English-only reaction keeps its English words, marked as English for screen readers.
  private static Shout In(string reaction, Shout english, Text.Language language) =>
    language != Text.Language.Spanish ? english
    : SpanishShouts.Quick.TryGetValue(reaction, out var spanish) ? spanish
    : english with { Lang = "en" };
}
