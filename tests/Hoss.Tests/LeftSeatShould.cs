using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

/// <summary>
/// A seat whose player left waits: nobody moves for it, so play stops at its move until a bot takes it (then the
/// bot plays through the same deciders) or the player comes back (docs/decisions/0004-leaving-a-game.md).
/// </summary>
public class LeftSeatShould
{
  private static Shuffler Seeded() => new(new Random(7));

  [Fact]
  public void Not_call_a_bot_for_a_seat_that_waits() =>
    BotTurn.Due(Given([.. Bidding, Left(Cid, 2)])).Should().BeNull();

  [Fact]
  public void Call_the_stand_in_bot_once_it_took_the_seat() =>
    BotTurn.Due(Given([.. Bidding, Left(Cid, 2), StandIn(2, "Ada", Ann)]) with { Version = 12 })
      .Should().Be(new BotTurn(Code.Value, new Seat(2), 12));

  [Fact]
  public void Stop_calling_the_bot_once_the_player_is_back() =>
    BotTurn.Due(Given([.. Bidding, Left(Cid, 2), StandIn(2, "Ada", Ann), Returned(Cid, 2)])).Should().BeNull();

  [Fact]
  public void Let_the_stand_in_bot_bid_through_the_human_rules()
  {
    var game = Given([.. Bidding, Left(Cid, 2), StandIn(2, "Ada", Ann)]);
    var move = BotBrain.Decide(BotView.For(game, new Seat(2))!, BotLevel.Easy, new Random(3));

    var events = BotMoves.Run(move, Cid, game, Seeded());

    events.OfType<IHossError>().Should().BeEmpty();
    events.OfType<V1.BidPlaced>().Single().PlayerId.Should().Be(Cid);
  }

  [Fact]
  public void Let_the_stand_in_bot_play_a_card_through_the_human_rules()
  {
    var game = Given([.. PlayingSpades, Left(Cid, 2), StandIn(2, "Ada", Ann, BotLevel.Medium)]);
    var move = BotBrain.Decide(BotView.For(game, new Seat(2))!, BotLevel.Medium, new Random(3));

    var events = BotMoves.Run(move, Cid, game, Seeded());

    events.Should().ContainSingle().Which.Should().BeOfType<V1.CardPlayed>().Which.PlayerId.Should().Be(Cid);
  }

  [Fact]
  public void Show_the_stand_in_bot_only_its_own_seat() =>
    BotView.For(Given([.. Bidding, Left(Cid, 2), StandIn(2, "Ada", Ann)]), new Seat(2))!.Hand.Should().Equal(FirstHands[new Seat(2)]);

  [Fact]
  public void Refuse_a_bid_for_a_seat_that_waits() =>
    Hoss.Features.PlaceBid.PlaceBidDecider.Decide(new Hoss.Features.PlaceBid.PlaceBid(Cid, Bid.One), Given([.. Bidding, Left(Cid, 2)]))
      .Should().Equal(new PlayerLeftTheGame(Cid));

  [Fact]
  public void Refuse_a_deal_for_a_seat_that_waits() =>
    DealHandDecider.Decide(new Hoss.Features.DealHand.DealHand(Bob), Deck.All, Given([.. ReadyToDeal, Left(Bob, 1)]))
      .Should().Equal(new PlayerLeftTheGame(Bob));

  [Fact]
  public void Refuse_trump_from_a_seat_that_waits() =>
    Hoss.Features.SelectTrump.SelectTrumpDecider.Decide(new Hoss.Features.SelectTrump.SelectTrump(Cid, Suit.Hearts), Given([.. SelectingTrump, Left(Cid, 2)]))
      .Should().Equal(new PlayerLeftTheGame(Cid));

  [Fact]
  public void Refuse_the_swap_from_a_seat_that_waits() =>
    Hoss.Features.AskPartnerCard.AskPartnerCardDecider.Decide(
        new Hoss.Features.AskPartnerCard.AskPartnerCard(Ann, PartnerCardRequest.Skip, null, null), Given([.. AnnHosses(Suit.Spades), Left(Ann, 0)]))
      .Should().Equal(new PlayerLeftTheGame(Ann));

  [Fact]
  public void Refuse_the_partner_s_card_from_a_seat_that_waits() =>
    Hoss.Features.GivePartnerCard.GivePartnerCardDecider.Decide(new Hoss.Features.GivePartnerCard.GivePartnerCard(Cid, Card.Parse("9C")),
        Given([.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard), Discarded(Ann, "9D"), Left(Cid, 2)]))
      .Should().Equal(new PlayerLeftTheGame(Cid));

  [Fact]
  public void Refuse_a_card_from_a_seat_that_waits() =>
    Hoss.Features.PlayCard.PlayCardDecider.Decide(new Hoss.Features.PlayCard.PlayCard(Cid, Card.Parse("JS")), Given([.. PlayingSpades, Left(Cid, 2)]))
      .Should().Equal(new PlayerLeftTheGame(Cid));

  [Fact]
  public void Refuse_a_rematch_from_a_player_who_left() =>
    Hoss.Features.Rematch.RematchDecider.Decide(new Hoss.Features.Rematch.Rematch(Dee, new GameId(777_777)), Given(Won(Left(Dee, 3))))
      .Should().Equal(new PlayerLeftTheGame(Dee));

  [Fact]
  public void Seat_the_stand_in_bot_in_the_rematch() =>
    Hoss.Features.Rematch.RematchDecider.NewGame(Given(Won(Left(Dee, 3), StandIn(3, "Ada", Ann, BotLevel.Medium))), new GameId(777_777))
      .Should().ContainEquivalentOf(new V1.BotSeated(Dee, "Ada", Team.EastWest, new Seat(3), BotLevel.Medium));

  [Fact]
  public void Seat_the_player_who_left_again_in_the_rematch_when_no_bot_took_their_seat() =>
    Hoss.Features.Rematch.RematchDecider.NewGame(Given(Won(Left(Dee, 3))), new GameId(777_777))
      .Should().ContainEquivalentOf(new V2.PlayerJoinedV2(Dee, "Dee", Team.EastWest, new Seat(3), SeatTokenHash: null));
}
