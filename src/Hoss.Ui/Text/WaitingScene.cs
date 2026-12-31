namespace Hoss.Ui.Text;

/// <summary>
/// What is being got ready while a player waits, in the order it is told: each has its line (<see cref="WaitingWords.Line"/>)
/// and its picture (Components/WaitingArt). The first three are the owner's; <see cref="Still"/> stays until the wait is over.
/// </summary>
public enum WaitingScene
{
  Table,
  Shuffle,
  Bots,
  Jacks,
  Seat,
  Suit,
  Count,
  Crown,
  Still,
}
