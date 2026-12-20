using Hoss.Ui.Text;
using Hoss.Ui.Theme;

namespace Hoss.Ui.Table;

/// <summary>
/// The table's Christmas shouts: in season (<see cref="Season.Christmas"/>, which the Christmas flag gates) a few are
/// added to the moments' own word lists, said in the same mood, picked the same way (<see cref="Reactions.Pick"/>).
/// Out of season every list is as it is.
/// </summary>
public static class ChristmasWords
{
  private static readonly Dictionary<WordList, Shout[]> Extra = new(ReferenceEqualityComparer.Instance)
  {
    [TrickWords.Winner] = ["Ho ho Hoss!", "Ho ho ho!"],
    [TrickWords.Loser] = ["Bah, humbug!"],
    [TrumpedWords.Winner] = ["Ho ho Hoss!"],
    [TrumpedWords.Victim] = ["Lump of coal!", "Bah, humbug!"],
    [HandMadeWords.Bidder] = ["Ho ho Hoss!", "Jingle bells!"],
    [SetWords.Ours] = ["Bah, humbug!"],
    [SetWords.Theirs] = ["Naughty list!"],
    [CleanSweepWords.Ours] = ["Sleigh ride!"],
    [CleanSweepWords.Theirs] = ["Christmas miracle!"],
    [SwingWords.Ours] = ["Ho ho Hoss!"],
    [GameOverWords.Won] = ["Merry Christmas!", "Ho ho Hoss!"],
    [GameOverWords.Lost] = ["Bah, humbug!"],
  };

  private static readonly Dictionary<WordList, WordList> Dressed = new(
    Extra.Select(e => KeyValuePair.Create(e.Key, new WordList(e.Key.Mood, [.. e.Key.Shouts, .. e.Value]))),
    ReferenceEqualityComparer.Instance);

  /// <summary>The words for <paramref name="list"/>'s moment in <paramref name="season"/>: its own, and the season's.</summary>
  public static WordList In(this WordList list, Season season) =>
    season == Season.Christmas && Dressed.TryGetValue(list, out var dressed) ? dressed : list;

  /// <summary>
  /// The words for <paramref name="list"/>'s moment (one of <see cref="ReactionWords.All"/>, the English lists that name
  /// each moment) in <paramref name="language"/> and <paramref name="season"/>.
  /// </summary>
  public static WordList In(this WordList list, Season season, Language language) =>
    language == Language.Spanish ? SpanishShouts.Of(list).InSpanish(list, season) : list.In(season);

  private static WordList InSpanish(this WordList spanish, WordList moment, Season season) =>
    season == Season.Christmas && SpanishShouts.Christmas.TryGetValue(moment, out var extra)
      ? new WordList(spanish.Mood, [.. spanish.Shouts, .. extra])
      : spanish;

  /// <summary>Every list as it is said at Christmas, for the checks that keep them short and varied.</summary>
  public static IReadOnlyList<WordList> All => [.. ReactionWords.All.Select(l => l.In(Season.Christmas))];

  /// <summary>Only the season's own shouts.</summary>
  public static IReadOnlyList<Shout> Shouts => [.. Extra.Values.SelectMany(s => s).Distinct()];
}
