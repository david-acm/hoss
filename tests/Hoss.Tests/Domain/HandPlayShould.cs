using Hoss.Domain;

namespace Hoss.Tests.Domain;

// The pieces together over a whole hand (the shape of legacy PlayCardShould.StartNewHandWhenAHandIsPlayed):
// first lead, 3-card tricks while a partner sits out, the winner leading on, and the score.
public class HandPlayShould
{
  private static List<Card> Hand(string cards) => [.. cards.Split(',').Select(Card.Parse)];

  [Fact]
  public void Score_an_east_west_hoss_that_takes_every_trick_for_east_west()
  {
    // Dealer 2; seat 1 (EastWest) hosses with spades trump, so seat 3 (after the dealer) sits out
    // and seat 0 leads (rule 11).
    var dealer = new Seat(2);
    var hosser = new Seat(1);
    var active = ActiveSeats.ForLonePlayer(hosser);
    var hands = new Dictionary<Seat, List<Card>>
    {
      [new Seat(0)] = Hand("9S,AH,KH,QH,JH,10H"),
      [new Seat(1)] = Hand("JS,JC,AS,KS,QS,10S"),
      [new Seat(2)] = Hand("AD,KD,QD,JD,10D,9D"),
    };

    var leader = active.FirstLead(dealer);
    leader.Should().Be(new Seat(0));

    var tricksTaken = new Dictionary<Team, int> { [Team.NorthSouth] = 0, [Team.EastWest] = 0 };
    for (var t = 0; t < HandScore.TricksPerHand; t++)
    {
      var trick = Trick.Start(leader, Suit.Spades, active);
      while (trick.NextToPlay is { } seat)
      {
        var card = trick.LegalPlays(hands[seat])[0];
        hands[seat].Remove(card);
        trick = trick.With(seat, card);
      }

      trick.Plays.Should().HaveCount(3);
      tricksTaken[trick.Winner.Seat.Team]++;
      leader = trick.NextLeader;
    }

    hands.Values.Should().OnlyContain(h => h.Count == 0);
    tricksTaken[Team.EastWest].Should().Be(6);

    var score = GameScore.Zero.Add(HandScore.For(hosser.Team, HandScore.HossBid, tricksTaken[Team.EastWest]));
    score.Should().Be(new GameScore(NorthSouth: 0, EastWest: 12));
  }
}
