using Hoss.Domain;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.GivePartnerCard;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.SelectTrump;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

/// <summary>
/// A whole Hoss hand through the deciders, exchange included (rules 1, 7, 8, decision 11): Ann (seat 0) hosses with
/// Spades trump, asks Cid for his best diamond while discarding the 9D in the same move, gets the KD (the ask is
/// only a request, so Cid keeps his AD) and takes all six tricks.
/// </summary>
public class HossHandWithExchangeShould
{
  // Bob (seat 1) deals. Spades trump: the JC is the left bar. The defenders hold no trump at all.
  private static readonly V1.HandDealt Deal = new(1, new Seat(1), new Dictionary<Seat, IReadOnlyList<Card>>
  {
    [new Seat(0)] = Cards("JS JC AS KS QS 9D"),
    [new Seat(1)] = Cards("AC KC QC 10C 9C JD"),
    [new Seat(2)] = Cards("AD KD QD 10D 10S 9S"),
    [new Seat(3)] = Cards("AH KH QH JH 10H 9H"),
  });

  private HossGame _game = Given([.. ReadyToDeal, Deal]);
  private readonly List<object> _events = [];

  /// <summary>Runs a decider on the current state, insists it was accepted, and folds what it decided.</summary>
  private IReadOnlyList<object> Step(Func<HossGame, IReadOnlyList<object>> decide)
  {
    var events = decide(_game);
    events.OfType<IHossError>().Should().BeEmpty();
    _game = HossGame.Fold(_game, events);
    _events.AddRange(events);
    return events;
  }

  private void Play(PlayerId player, string card) => Step(g => PlayCardDecider.Decide(new PlayCard(player, Card.Parse(card)), g));

  [Fact]
  public void Score_plus_12_for_a_hoss_that_takes_every_trick_after_an_exchange()
  {
    Step(g => PlaceBidDecider.Decide(new PlaceBid(Cid, Bid.Pass), g));
    Step(g => PlaceBidDecider.Decide(new PlaceBid(Dee, Bid.Pass), g));
    Step(g => PlaceBidDecider.Decide(new PlaceBid(Ann, Bid.Hoss), g));
    Step(g => PlaceBidDecider.Decide(new PlaceBid(Bob, Bid.Pass), g));
    Step(g => PlaceBidDecider.Decide(new PlaceBid(Cid, Bid.Pass), g));
    Step(g => PlaceBidDecider.Decide(new PlaceBid(Dee, Bid.Pass), g))
      .Should().Equal(Placed(Dee, Bid.Pass), new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, new Seat(2)));

    Step(g => SelectTrumpDecider.Decide(new SelectTrump(Ann, Suit.Spades), g));
    _game.Stage.Should().Be(GameStage.Exchanging);

    Step(g => AskPartnerCardDecider.Decide(new AskPartnerCard(Ann, PartnerCardRequest.BestOf, Suit.Diamonds, Card.Parse("9D")), g))
      .Should().Equal(Asked(Ann, PartnerCardRequest.BestOf, Suit.Diamonds), Discarded(Ann, "9D"));
    Step(g => GivePartnerCardDecider.Decide(new GivePartnerCard(Cid, Card.Parse("KD")), g))   // not his best: his choice
      .Should().Equal(Gave(Cid, "KD"));

    _game.Stage.Should().Be(GameStage.Playing);
    _game.Hands[new Seat(0)].Should().BeEquivalentTo(Cards("JS JC AS KS QS KD"));
    _game.CurrentSeat.Should().Be(new Seat(0));                  // the bid winner leads (decision 11)

    Play(Ann, "QS"); Play(Bob, "9C"); Play(Dee, "AH");           // the defenders hold no trump
    Play(Ann, "JS"); Play(Bob, "10C"); Play(Dee, "KH");
    Play(Ann, "JC"); Play(Bob, "QC"); Play(Dee, "QH");           // the left bar
    Play(Ann, "AS"); Play(Bob, "KC"); Play(Dee, "JH");
    Play(Ann, "KS"); Play(Bob, "AC"); Play(Dee, "10H");
    Play(Ann, "KD"); Play(Bob, "JD"); Play(Dee, "9H");           // the partner's card takes the last trick

    _events.OfType<V1.TrickWon>().Should().HaveCount(6).And.OnlyContain(t => t.Seat == new Seat(0));
    _events.Last().Should().Be(new V1.HandScored(Team.NorthSouth, 12, new GameScore(12, 0)));
    _game.LastHand.Should().Be(new HandResult(1, new PlacedBid(Ann, new Seat(0), Bid.Hoss), Suit.Spades, new Seat(0),
      Points: 12, NorthSouthTricks: 6, EastWestTricks: 0));
    _game.LastTrick!.Plays.Select(p => p.Card).Should().Equal(Cards("KD JD 9H"));
  }
}
