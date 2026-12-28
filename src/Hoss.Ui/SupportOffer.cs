using Hoss.Features.GetFeatures;

namespace Hoss.Ui;

/// <summary>
/// Whether the game-won screen offers support beside PLAY AGAIN: after a win of the viewer's team that is due for it
/// (<see cref="TipPromptMemory"/> counts them), never to a supporter, and only with the tip jar on and a way to tip.
/// One for each time the screen opens.
/// </summary>
public sealed class SupportOffer(FeatureFlags flags, Tips tips, TipPromptMemory prompt)
{
  private bool _due;
  private bool _asking;
  private int? _asked;

  private bool Possible => flags.IsOn(HossFeatures.TipJar) && tips.Available;

  public bool ShownAfter(bool ourWin) => ourWin && Possible && _due;

  /// <summary>
  /// Asks the device whether this win is due, once for each game however often the screen is drawn. Answers whether the
  /// screen has something new to draw.
  /// </summary>
  public async Task<bool> AskAsync(int gameId, bool ourWin)
  {
    if (_asking || _asked == gameId || !ourWin || !Possible)
      return false;
    _asking = true;
    try
    {
      var due = await prompt.OnWinAsync(gameId) is not null;
      _asked = gameId;
      if (due == _due)
        return false;
      _due = due;
      return true;
    }
    finally
    {
      _asking = false;
    }
  }

  /// <summary>The player has tipped: no more offer on this screen.</summary>
  public void Withdraw() => _due = false;
}
