namespace Hoss.Domain.Bots;

/// <summary>What the bids so far say about the hands Hard cannot see (stub: not written yet).</summary>
internal sealed class Auction
{
  public bool SaysNothing => throw new NotImplementedException();

  public static Auction Read(Seat me, Seat dealer, IReadOnlyList<PlacedBid> bids) => throw new NotImplementedException();

  public double Misfit(ReadOnlySpan<int> hands) => throw new NotImplementedException();

  public void Deal(int[] hands, int unseen, ReadOnlySpan<int> need, Random rng) => throw new NotImplementedException();
}
