using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>Tonight's series as the viewer reads it: "GAME 3 · US 2 – THEM 0" (their side first), and the next game's button.</summary>
public static class SeriesLine
{
  public static string For(SeriesView series, Team us, Text.Words? words = null)
  {
    var (mine, theirs) = us == Team.NorthSouth ? (series.NorthSouth, series.EastWest) : (series.EastWest, series.NorthSouth);
    return (words ?? Text.Words.English).Table.Series(series.Game, mine, theirs);
  }

  /// <summary>"PLAY GAME 4": PLAY AGAIN once the night is a series.</summary>
  public static string PlayNext(SeriesView series, Text.Words? words = null) => (words ?? Text.Words.English).Table.PlayGame(series.Game + 1);
}
