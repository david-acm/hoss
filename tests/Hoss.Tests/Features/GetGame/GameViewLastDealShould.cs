using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

/// <summary>SEE THE HANDS on the wire: a scored hand's deal for everyone, never the hand in play.</summary>
public class GameViewLastDealShould
{
  private static readonly object[] HandOver = [.. PlayingSpades, .. SpadesTricks(6), new V1.HandScored(Team.NorthSouth, 3, new GameScore(3, 0))];

  [Fact]
  public void Show_every_seat_of_the_scored_hand_as_it_was_dealt()
  {
    var deal = GameView.For(Given(HandOver), viewer: Ann).LastDeal!;

    deal.HandNumber.Should().Be(1);
    deal.Dealer.Should().Be(1);
    deal.Hands.Should().BeEquivalentTo(FirstHands.OrderBy(h => h.Key.Number).Select(h => new SeatCardsView(h.Key.Number, h.Value)),
      o => o.WithStrictOrdering());
    deal.Swap.Should().BeNull();
  }

  [Fact]
  public void Show_the_same_deal_to_a_viewer_with_no_seat()
  {
    var game = Given(HandOver);

    GameView.For(game, viewer: null).LastDeal.Should().BeEquivalentTo(GameView.For(game, viewer: Ann).LastDeal);
  }

  [Fact]
  public void Never_show_the_hand_in_play()
  {
    GameView.For(Given([.. PlayingSpades, .. SpadesTricks(5)]), viewer: Ann).LastDeal.Should().BeNull();
    GameView.For(Given([.. HandOver, new V1.HandDealt(2, new Seat(2), FirstHands)]), viewer: Ann).LastDeal.Should().BeNull();
  }

  [Fact]
  public void Show_the_Hoss_swap_but_not_the_discard()
  {
    var game = Given([
      .. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestOf, Suit.Diamonds), Discarded(Ann, "9D"), Gave(Cid, "KC"),
      new V1.HandScored(Team.NorthSouth, 12, new GameScore(12, 0))]);

    GameView.For(game, viewer: Bob).LastDeal!.Swap.Should().Be(
      new SwapView(LoneSeat: 0, Partner: 2, new PartnerAsk(PartnerCardRequest.BestOf, Suit.Diamonds), Card.Parse("KC")));
  }

  [Fact]
  public void Show_a_skipped_swap_with_no_card()
  {
    var game = Given([.. AnnPlaysAloneSpades, new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0))]);

    GameView.For(game, viewer: null).LastDeal!.Swap.Should().Be(
      new SwapView(LoneSeat: 0, Partner: 2, new PartnerAsk(PartnerCardRequest.Skip, null), Given: null));
  }
}
