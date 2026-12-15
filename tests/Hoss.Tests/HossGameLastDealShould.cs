using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

/// <summary>SEE THE HANDS: the snapshot keeps the last scored hand as it was dealt, and never the hand in play.</summary>
public class HossGameLastDealShould
{
  private static readonly V1.HandScored Scored = new(Team.NorthSouth, 3, new GameScore(3, 0));

  private static readonly object[] HandOver = [.. PlayingSpades, .. SpadesTricks(6), Scored];

  /// <summary>Ann hosses in spades, asks Cid for his best diamond (discarding the 9D) and gets the KC, then the hand is scored.</summary>
  private static readonly object[] HossHandOver =
  [
    .. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestOf, Suit.Diamonds), Discarded(Ann, "9D"), Gave(Cid, "KC"),
    new V1.HandScored(Team.NorthSouth, 12, new GameScore(12, 0)),
  ];

  [Fact]
  public void Keep_no_deal_while_the_hand_is_in_play()
  {
    Given([.. PlayingSpades, .. SpadesTricks(3)]).LastDeal.Should().BeNull();
  }

  [Fact]
  public void Keep_every_seat_as_dealt_once_the_hand_is_scored()
  {
    var deal = Given(HandOver).LastDeal!;

    deal.HandNumber.Should().Be(1);
    deal.Dealer.Should().Be(new Seat(1));
    deal.Hands.Should().BeEquivalentTo(FirstHands);
    deal.LoneSeat.Should().BeNull();
    deal.Ask.Should().BeNull();
    deal.Given.Should().BeNull();
  }

  [Fact]
  public void Keep_the_hands_as_dealt_before_the_swap_and_the_swap_itself()
  {
    var deal = Given(HossHandOver).LastDeal!;

    deal.Hands[new Seat(0)].Should().Equal(FirstHands[new Seat(0)]);   // still holding the 9D, not the KC
    deal.Hands[new Seat(2)].Should().Equal(FirstHands[new Seat(2)]);
    deal.LoneSeat.Should().Be(new Seat(0));
    deal.SittingOut.Should().Be(new Seat(2));
    deal.Ask.Should().Be(new PartnerAsk(PartnerCardRequest.BestOf, Suit.Diamonds));
    deal.Given.Should().Be(Card.Parse("KC"));
  }

  [Fact]
  public void Keep_the_last_deal_once_the_game_is_won()
  {
    Given([.. HandOver, new V1.GameWon(Team.NorthSouth)]).LastDeal.Should().NotBeNull();
  }

  [Fact]
  public void Forget_the_last_deal_at_the_next_deal()
  {
    Given([.. HandOver, new V1.HandDealt(2, new Seat(2), FirstHands)]).LastDeal.Should().BeNull();
  }

  [Fact]
  public void Not_carry_the_dealt_cards_past_the_scoring()
  {
    Given(HandOver).Dealt.Should().BeEmpty();
  }
}
