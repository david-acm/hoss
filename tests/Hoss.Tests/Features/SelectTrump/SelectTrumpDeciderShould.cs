using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.SelectTrump;

// Cid (seat 2) won the bidding; Bob (seat 1) dealt.
public class SelectTrumpDeciderShould
{
  private static IReadOnlyList<object> SelectTrump(HossGame state, PlayerId player, Suit trump) =>
    Hoss.Features.SelectTrump.SelectTrumpDecider.Decide(new Hoss.Features.SelectTrump.SelectTrump(player, trump), state);

  [Theory]
  [InlineData(Suit.Clubs)]
  [InlineData(Suit.Diamonds)]
  [InlineData(Suit.Hearts)]
  [InlineData(Suit.Spades)]
  public void Let_the_bid_winner_name_any_suit(Suit trump) =>
    SelectTrump(Given(SelectingTrump), Cid, trump).Should().Equal(new V1.TrumpSelected(Cid, trump));

  [Fact]
  public void Reject_anyone_but_the_bid_winner() =>
    SelectTrump(Given(SelectingTrump), Dee, Suit.Hearts).Should().Equal(new NotYourTurn(Dee, new Seat(2)));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    SelectTrump(Given(SelectingTrump), new PlayerId(9), Suit.Hearts).Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Reject_trump_while_bidding() =>
    SelectTrump(Given(Bidding), Cid, Suit.Hearts).Should().Equal(new WrongStage(GameStage.SelectingTrump, GameStage.Bidding));

  [Fact]
  public void Reject_naming_trump_twice() =>
    SelectTrump(Given(PlayingSpades), Cid, Suit.Hearts).Should().Equal(new WrongStage(GameStage.SelectingTrump, GameStage.Playing));

  [Fact]
  public void Reject_a_suit_that_does_not_exist() =>
    SelectTrump(Given(SelectingTrump), Cid, (Suit)7).Should().Equal(new UnknownSuit((Suit)7));
}
