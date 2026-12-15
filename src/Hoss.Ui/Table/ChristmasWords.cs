using Hoss.Ui.Theme;

namespace Hoss.Ui.Table;

/// <summary>Stub (red): the season's shouts come with the next commit.</summary>
public static class ChristmasWords
{
  public static WordList In(this WordList list, Season season) => list;

  public static IReadOnlyList<WordList> All => ReactionWords.All;

  public static IReadOnlyList<Shout> Shouts => [];
}
