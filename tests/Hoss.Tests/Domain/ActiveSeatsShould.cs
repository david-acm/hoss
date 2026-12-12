using Hoss.Domain;

namespace Hoss.Tests.Domain;

public class ActiveSeatsShould
{
  private static Seat S(int number) => new(number);

  [Fact]
  public void Seat_everyone_when_nobody_goes_alone()
  {
    ActiveSeats.Everyone.Seats.Should().Equal(S(0), S(1), S(2), S(3));
    ActiveSeats.Everyone.Count.Should().Be(4);
    ActiveSeats.Everyone.SittingOut.Should().BeNull();
  }

  [Theory]
  [InlineData(0, 2)]
  [InlineData(1, 3)]
  [InlineData(2, 0)]
  [InlineData(3, 1)]
  public void Sit_out_the_partner_of_a_lone_player(int lonePlayer, int partner)
  {
    var active = ActiveSeats.ForLonePlayer(S(lonePlayer));

    active.SittingOut.Should().Be(S(partner));
    active.Count.Should().Be(3);
    active.Seats.Should().HaveCount(3).And.NotContain(S(partner)).And.Contain(S(lonePlayer));
    active.Contains(S(partner)).Should().BeFalse();
    active.Contains(S(lonePlayer)).Should().BeTrue();
  }

  [Theory]
  [InlineData(0, 1)]
  [InlineData(1, 2)]
  [InlineData(2, 3)]
  [InlineData(3, 0)]
  public void Go_clockwise_round_a_full_table(int seat, int next) =>
    ActiveSeats.Everyone.After(S(seat)).Should().Be(S(next));

  [Theory]
  [InlineData(0, 2)]   // seat 1 sits out
  [InlineData(2, 3)]
  [InlineData(3, 0)]
  public void Skip_the_seat_that_sits_out(int seat, int next) =>
    ActiveSeats.ForLonePlayer(S(3)).After(S(seat)).Should().Be(S(next));

  [Theory]
  [InlineData(0, 1)]
  [InlineData(1, 2)]
  [InlineData(2, 3)]
  [InlineData(3, 0)]
  public void Let_the_player_after_the_dealer_lead_first(int dealer, int leader) =>
    ActiveSeats.Everyone.FirstLead(S(dealer)).Should().Be(S(leader));

  [Fact]
  public void Let_the_next_active_seat_lead_first_when_the_player_after_the_dealer_sits_out()
  {
    // Dealer 0; seat 3 hosses, so seat 1 (after the dealer) sits out and seat 2 leads (rule 11).
    ActiveSeats.ForLonePlayer(S(3)).FirstLead(S(0)).Should().Be(S(2));
  }

  [Fact]
  public void Let_the_player_after_the_dealer_lead_first_even_when_the_dealer_sits_out()
  {
    // Dealer 0 sits out because seat 2 hosses; seat 1 still leads.
    ActiveSeats.ForLonePlayer(S(2)).FirstLead(S(0)).Should().Be(S(1));
  }
}
