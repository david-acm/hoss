using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>Tonight's series as the viewer reads it: "GAME 3 · US 2 – THEM 0" (their side first), and the next game's button.</summary>
public static class SeriesLine
{
  public static string For(SeriesView series, Team us) => throw new NotImplementedException();

  /// <summary>"PLAY GAME 4": PLAY AGAIN once the night is a series.</summary>
  public static string PlayNext(SeriesView series) => throw new NotImplementedException();
}
