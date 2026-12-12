using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.AskPartnerCard;

// Ann (seat 0) hossed and named Spades; her partner Cid (seat 2) sits out. Rules 7 and 8.
public class AskPartnerCardDeciderShould
{
  private static IReadOnlyList<object> Ask(HossGame state, PlayerId player, PartnerCardRequest request, Suit? suit = null) =>
    Hoss.Features.AskPartnerCard.AskPartnerCardDecider.Decide(new Hoss.Features.AskPartnerCard.AskPartnerCard(player, request, suit), state);

  private static readonly HossGame Exchanging = Given(AnnHosses(Suit.Spades));

  [Fact]
  public void Let_the_lone_player_skip_the_exchange() =>
    Ask(Exchanging, Ann, PartnerCardRequest.Skip).Should().Equal(Asked(Ann, PartnerCardRequest.Skip));

  [Fact]
  public void Let_the_lone_player_ask_for_the_partners_best_card() =>
    Ask(Exchanging, Ann, PartnerCardRequest.BestCard).Should().Equal(Asked(Ann, PartnerCardRequest.BestCard));

  [Theory]
  [InlineData(Suit.Clubs)]
  [InlineData(Suit.Diamonds)]
  [InlineData(Suit.Hearts)]
  [InlineData(Suit.Spades)]
  public void Let_the_lone_player_ask_for_the_partners_best_of_any_suit(Suit suit) =>
    Ask(Exchanging, Ann, PartnerCardRequest.BestOf, suit).Should().Equal(Asked(Ann, PartnerCardRequest.BestOf, suit));

  [Fact]
  public void Let_a_dealer_who_overcalled_with_Double_Hoss_ask_too()
  {
    // Cid hosses, Bob (the dealer) overcalls: Bob goes alone and Dee (seat 3) sits out (rule 5).
    var state = Given([.. Bidding, Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss),
      new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, new Seat(3)), new V1.TrumpSelected(Bob, Suit.Hearts)]);

    Ask(state, Bob, PartnerCardRequest.BestOf, Suit.Hearts).Should().Equal(Asked(Bob, PartnerCardRequest.BestOf, Suit.Hearts));
  }

  [Fact]
  public void Reject_a_defender() =>
    Ask(Exchanging, Dee, PartnerCardRequest.Skip).Should().Equal(new NotYourTurn(Dee, new Seat(0)));

  [Fact]
  public void Reject_the_partner_who_sits_out() =>
    Ask(Exchanging, Cid, PartnerCardRequest.BestCard).Should().Equal(new NotYourTurn(Cid, new Seat(0)));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    Ask(Exchanging, new PlayerId(9), PartnerCardRequest.Skip).Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Reject_an_exchange_after_a_normal_bid() =>
    Ask(Given(PlayingSpades), Cid, PartnerCardRequest.Skip).Should().Equal(new WrongStage(GameStage.Exchanging, GameStage.Playing));

  [Fact]
  public void Reject_an_exchange_before_trump_is_named() =>
    Ask(Given([.. AnnHosses(Suit.Spades)[..^1]]), Ann, PartnerCardRequest.Skip)
      .Should().Equal(new WrongStage(GameStage.Exchanging, GameStage.SelectingTrump));

  [Fact]
  public void Reject_asking_again_once_the_partners_card_is_in() =>
    Ask(Given([.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard), new V1.PartnerCardGiven(Cid, Card.Parse("KH"))]),
      Ann, PartnerCardRequest.BestCard).Should().Equal(new PartnerCardAlreadyAsked(Ann));

  [Fact]
  public void Reject_best_of_without_a_suit() =>
    Ask(Exchanging, Ann, PartnerCardRequest.BestOf).Should().Equal(new InvalidPartnerRequest(PartnerCardRequest.BestOf, null));

  [Theory]
  [InlineData(PartnerCardRequest.Skip)]
  [InlineData(PartnerCardRequest.BestCard)]
  public void Reject_a_suit_with_a_request_that_takes_none(PartnerCardRequest request) =>
    Ask(Exchanging, Ann, request, Suit.Hearts).Should().Equal(new InvalidPartnerRequest(request, Suit.Hearts));

  [Fact]
  public void Reject_a_request_that_does_not_exist() =>
    Ask(Exchanging, Ann, (PartnerCardRequest)7).Should().Equal(new InvalidPartnerRequest((PartnerCardRequest)7, null));

  [Fact]
  public void Reject_a_suit_that_does_not_exist() =>
    Ask(Exchanging, Ann, PartnerCardRequest.BestOf, (Suit)7).Should().Equal(new InvalidPartnerRequest(PartnerCardRequest.BestOf, (Suit)7));
}
