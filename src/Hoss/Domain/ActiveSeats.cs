namespace Hoss.Domain;

/// <summary>
/// The seats that play this hand. Normally all four; when a player goes alone (Hoss or Double Hoss)
/// their partner sits out, so a trick has three cards (rules 5 and 7). Turn order skips the seat that
/// sits out.
/// </summary>
public sealed record ActiveSeats(Seat? SittingOut)
{
  public static ActiveSeats Everyone { get; } = new((Seat?)null);

  /// <summary>A lone player (Hoss or Double Hoss): their partner sits out.</summary>
  public static ActiveSeats ForLonePlayer(Seat lonePlayer) => throw new NotImplementedException();

  /// <summary>How many cards make a complete trick.</summary>
  public int Count => throw new NotImplementedException();

  /// <summary>The active seats, clockwise from seat 0.</summary>
  public IReadOnlyList<Seat> Seats => throw new NotImplementedException();

  public bool Contains(Seat seat) => throw new NotImplementedException();

  /// <summary>The next active seat clockwise after <paramref name="seat"/>.</summary>
  public Seat After(Seat seat) => throw new NotImplementedException();

  /// <summary>Who leads the first trick: the player after the dealer, skipping a seat that sits out (rule 11).</summary>
  public Seat FirstLead(Seat dealer) => throw new NotImplementedException();
}
