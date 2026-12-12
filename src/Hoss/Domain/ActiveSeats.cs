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
  public static ActiveSeats ForLonePlayer(Seat lonePlayer) =>
    new(new Seat((lonePlayer.Number + 2) % Seat.Count));

  /// <summary>How many cards make a complete trick.</summary>
  public int Count => SittingOut is null ? Seat.Count : Seat.Count - 1;

  /// <summary>The active seats, clockwise from seat 0.</summary>
  public IReadOnlyList<Seat> Seats => [.. Seat.All.Where(Contains)];

  public bool Contains(Seat seat) => seat != SittingOut;

  /// <summary>The next active seat clockwise after <paramref name="seat"/>.</summary>
  public Seat After(Seat seat)
  {
    var next = Clockwise(seat);
    return Contains(next) ? next : Clockwise(next);
  }

  /// <summary>Who leads the first trick: the player after the dealer, skipping a seat that sits out (rule 11).</summary>
  public Seat FirstLead(Seat dealer) => After(dealer);

  private static Seat Clockwise(Seat seat) => new((seat.Number + 1) % Seat.Count);
}
