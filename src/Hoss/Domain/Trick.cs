namespace Hoss.Domain;

/// <summary>One card played to a trick, by the seat that played it.</summary>
public sealed record Play(Seat Seat, Card Card);

/// <summary>
/// A trick in progress: who led, the trump, which seats play, and the cards played so far in order.
/// Complete once every active seat has played. Pure: illegal moves are the decider's to reject (as
/// <see cref="IHossError"/> events) before calling <see cref="With"/>, which only guards its invariants.
/// </summary>
public sealed record Trick
{
  private Trick(Seat leader, Suit trump, ActiveSeats active, IReadOnlyList<Play> plays)
  {
    Leader = leader;
    Trump = trump;
    Active = active;
    Plays = plays;
  }

  public Seat Leader { get; }

  public Suit Trump { get; }

  public ActiveSeats Active { get; }

  public IReadOnlyList<Play> Plays { get; }

  public static Trick Start(Seat leader, Suit trump, ActiveSeats active) => throw new NotImplementedException();

  /// <summary>The card led, or null before the first play.</summary>
  public Card? Led => throw new NotImplementedException();

  public bool IsComplete => throw new NotImplementedException();

  /// <summary>The seat to play next, or null once the trick is complete.</summary>
  public Seat? NextToPlay => throw new NotImplementedException();

  /// <summary>This trick with <paramref name="card"/> played by <paramref name="seat"/>.</summary>
  public Trick With(Seat seat, Card card) => throw new NotImplementedException();

  /// <summary>The cards of <paramref name="hand"/> that may be played to this trick (follow the led effective suit if you can).</summary>
  public IReadOnlyList<Card> LegalPlays(IReadOnlyList<Card> hand) => throw new NotImplementedException();

  public bool IsLegal(Card card, IReadOnlyList<Card> hand) => throw new NotImplementedException();

  /// <summary>The winning play of a complete trick.</summary>
  public Play Winner => throw new NotImplementedException();

  /// <summary>Who leads the next trick: the winner of this one.</summary>
  public Seat NextLeader => throw new NotImplementedException();
}
