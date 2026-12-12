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

  public static Trick Start(Seat leader, Suit trump, ActiveSeats active)
  {
    if (!active.Contains(leader))
      throw new ArgumentException($"Seat {leader} sits out this hand and cannot lead.", nameof(leader));
    return new(leader, trump, active, []);
  }

  /// <summary>The card led, or null before the first play.</summary>
  public Card? Led => Plays.Count > 0 ? Plays[0].Card : null;

  public bool IsComplete => Plays.Count == Active.Count;

  /// <summary>The seat to play next, or null once the trick is complete.</summary>
  public Seat? NextToPlay => IsComplete ? null : Plays.Count == 0 ? Leader : Active.After(Plays[^1].Seat);

  /// <summary>This trick with <paramref name="card"/> played by <paramref name="seat"/>.</summary>
  public Trick With(Seat seat, Card card)
  {
    if (NextToPlay is not { } next)
      throw new InvalidOperationException("The trick is complete.");
    if (seat != next)
      throw new ArgumentException($"Seat {next} plays next, not seat {seat}.", nameof(seat));
    return new(Leader, Trump, Active, [.. Plays, new Play(seat, card)]);
  }

  /// <summary>The cards of <paramref name="hand"/> that may be played to this trick (follow the led effective suit if you can).</summary>
  public IReadOnlyList<Card> LegalPlays(IReadOnlyList<Card> hand) => Trumps.LegalPlays(hand, Led, Trump);

  public bool IsLegal(Card card, IReadOnlyList<Card> hand) => LegalPlays(hand).Contains(card);

  /// <summary>The winning play of a complete trick.</summary>
  public Play Winner => IsComplete
    ? Plays[Trumps.WinningPlay([.. Plays.Select(p => p.Card)], Trump)]
    : throw new InvalidOperationException("The trick is not complete.");

  /// <summary>Who leads the next trick: the winner of this one.</summary>
  public Seat NextLeader => Winner.Seat;
}
