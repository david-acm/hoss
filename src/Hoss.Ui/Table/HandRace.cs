using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>The hand as a race for its six tricks. A stub: the next commit makes its tests pass.</summary>
public sealed record HandRace(bool Ours, Bid Bid, int Us, int Them)
{
  public const int Tricks = HandScore.TricksPerHand;

  public int Goal => throw new NotImplementedException();
  public int Line => throw new NotImplementedException();
  public bool Made => throw new NotImplementedException();
  public bool Set => throw new NotImplementedException();
  public int More => throw new NotImplementedException();
  public int Left => throw new NotImplementedException();
}
