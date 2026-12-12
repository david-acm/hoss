using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.GivePartnerCard;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.SelectTrump;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.Bots;

/// <summary>A bot move runs exactly the decider a human's request runs.</summary>
public class BotMovesShould
{
  private static Shuffler Seeded() => new(new Random(7));

  [Fact]
  public void Deal_through_the_DealHand_decider() =>
    BotMoves.Run(new BotMove.Deal(), Bob, Given(ReadyToDeal), Seeded()).Should().BeEquivalentTo(
      DealHandDecider.Decide(new Hoss.Features.DealHand.DealHand(Bob), Seeded().Shuffle(Deck.All), Given(ReadyToDeal)));

  [Fact]
  public void Bid_through_the_PlaceBid_decider() =>
    BotMoves.Run(new BotMove.Bid(Bid.Two), Cid, Given(Bidding), Seeded()).Should().Equal(
      PlaceBidDecider.Decide(new Hoss.Features.PlaceBid.PlaceBid(Cid, Bid.Two), Given(Bidding)));

  [Fact]
  public void Reject_a_bid_the_way_PlaceBid_does() =>
    BotMoves.Run(new BotMove.Bid(Bid.Two), Ann, Given(Bidding), Seeded()).Should().ContainSingle().Which.Should().BeOfType<NotYourTurn>();

  [Fact]
  public void Name_trump_through_the_SelectTrump_decider() =>
    BotMoves.Run(new BotMove.NameTrump(Suit.Hearts), Cid, Given(SelectingTrump), Seeded()).Should().Equal(
      SelectTrumpDecider.Decide(new Hoss.Features.SelectTrump.SelectTrump(Cid, Suit.Hearts), Given(SelectingTrump)));

  [Fact]
  public void Ask_through_the_AskPartnerCard_decider()
  {
    var game = Given(AnnHosses(Suit.Spades));
    BotMoves.Run(new BotMove.AskPartner(PartnerCardRequest.BestOf, Suit.Hearts, Card.Parse("9D")), Ann, game, Seeded()).Should().Equal(
      AskPartnerCardDecider.Decide(new Hoss.Features.AskPartnerCard.AskPartnerCard(Ann, PartnerCardRequest.BestOf, Suit.Hearts, Card.Parse("9D")), game));
  }

  [Fact]
  public void Give_through_the_GivePartnerCard_decider()
  {
    var game = Given([.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard), Discarded(Ann, "9D")]);
    BotMoves.Run(new BotMove.GiveCard(Card.Parse("KH")), Cid, game, Seeded()).Should().Equal(
      GivePartnerCardDecider.Decide(new Hoss.Features.GivePartnerCard.GivePartnerCard(Cid, Card.Parse("KH")), game));
  }

  [Fact]
  public void Play_through_the_PlayCard_decider() =>
    BotMoves.Run(new BotMove.Play(Card.Parse("JS")), Cid, Given(PlayingSpades), Seeded()).Should().Equal(
      PlayCardDecider.Decide(new Hoss.Features.PlayCard.PlayCard(Cid, Card.Parse("JS")), Given(PlayingSpades)));
}
