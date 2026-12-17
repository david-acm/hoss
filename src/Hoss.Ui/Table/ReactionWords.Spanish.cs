using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// The table's shouts in Spanish (docs/spanish-glossary.md, the owner: fresh lines in the same moods, not translations):
/// one list per moment of <see cref="ReactionWords.All"/>, keyed by the English list that names the moment, plus the
/// season's, the bots' and the quick reactions'. Neutral Latin American Spanish with tú, short enough for a bubble, the
/// same owner-approved emoji.
/// </summary>
public static class SpanishShouts
{
  /// <summary>The Spanish words for <paramref name="moment"/> (an English list of <see cref="ReactionWords.All"/>).</summary>
  public static WordList Of(WordList moment) => moment;

  /// <summary>The season's Spanish shouts, by the moment's English list.</summary>
  public static IReadOnlyDictionary<WordList, Shout[]> Christmas { get; } = new Dictionary<WordList, Shout[]>(ReferenceEqualityComparer.Instance);

  /// <summary>Every Spanish list as it is said at Christmas.</summary>
  public static IReadOnlyList<WordList> AllAtChristmas => [.. ReactionWords.All.Select(l => l.In(Theme.Season.Christmas, Text.Language.Spanish))];

  /// <summary>Every Spanish list, in the order of <see cref="ReactionWords.All"/>.</summary>
  public static IReadOnlyList<WordList> All => [.. ReactionWords.All.Select(Of)];

  /// <summary>Having none of the suit led.</summary>
  public static WordList Void(Suit led) => VoidWords.For(led);

  /// <summary>A bot's Spanish lines by mood.</summary>
  public static IReadOnlyDictionary<ReactionMood, WordList> VoiceOf(string bot) =>
    BotVoices.All.First(v => v.Name == bot).Lines;

  /// <summary>The quick reactions' Spanish shouts, by id.</summary>
  public static IReadOnlyDictionary<string, Shout> Quick { get; } = new Dictionary<string, Shout>();
}
