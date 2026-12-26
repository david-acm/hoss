using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Domain.Bots;

public class EasyBotShould
{
  private static readonly IReadOnlyList<int> Seeds = [.. Enumerable.Range(0, 200)];

  private static BotView ViewOf(object[] events, int seat) => BotView.For(Given(events), new Seat(seat))!;

  private static IEnumerable<BotMove> Moves(BotView view) => Seeds.Select(seed => EasyBot.Decide(view, new Random(seed)));

  [Fact]
  public void Deal_when_it_is_the_dealer() =>
    Moves(ViewOf(ReadyToDeal, 1)).Should().AllBeOfType<BotMove.Deal>();

  [Fact]
  public void Bid_only_legal_bids_and_more_than_one_of_them()
  {
    var view = ViewOf(Bidding, 2);
    var bids = Moves(view).Cast<BotMove.Bid>().Select(b => b.Value).ToList();

    bids.Should().OnlyContain(b => view.LegalBids.Contains(b));
    bids.Distinct().Should().HaveCountGreaterThan(1);
  }

  [Fact]
  public void Never_pass_when_stuck_as_dealer() =>
    Moves(ViewOf([.. Bidding, Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)], 1))
      .Cast<BotMove.Bid>().Should().OnlyContain(b => b.Value != Bid.Pass);

  /// <summary>A beginner still leaves its partner's Hoss to them, but may answer the other team's with anything legal.</summary>
  [Fact]
  public void Leave_its_partners_hoss_alone()
  {
    Moves(ViewOf([.. Bidding, Placed(Cid, Bid.Hoss)], 0)).Should().AllBeEquivalentTo(new BotMove.Bid(Bid.Pass));
    Moves(ViewOf([.. Bidding, Placed(Cid, Bid.Hoss)], 1)).Cast<BotMove.Bid>().Select(b => b.Value).Should().Contain([Bid.Pass, Bid.DoubleHoss]);
  }

  [Fact]
  public void Name_a_trump_suit() =>
    Moves(ViewOf(SelectingTrump, 2)).Cast<BotMove.NameTrump>().Should().OnlyContain(m => Enum.IsDefined(m.Trump));

  [Fact]
  public void Answer_the_exchange_in_every_way_the_rules_allow()
  {
    var view = ViewOf(AnnHosses(Suit.Spades), 0);
    var asks = Moves(view).Cast<BotMove.AskPartner>().ToList();

    asks.Where(a => a.Request == PartnerCardRequest.Skip).Should().NotBeEmpty().And.OnlyContain(a => a.Suit == null && a.Discard == null);
    asks.Where(a => a.Request == PartnerCardRequest.BestCard).Should().NotBeEmpty().And.OnlyContain(a => a.Suit == null);
    asks.Where(a => a.Request == PartnerCardRequest.BestOf).Should().NotBeEmpty().And.OnlyContain(a => a.Suit != null);
    asks.Where(a => a.Request != PartnerCardRequest.Skip).Should().OnlyContain(a => view.Hand.Contains(a.Discard!));
  }

  [Fact]
  public void Give_a_card_it_holds()
  {
    var view = ViewOf([.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard), Discarded(Ann, "9D")], 2);

    Moves(view).Cast<BotMove.GiveCard>().Should().OnlyContain(m => view.Hand.Contains(m.Card));
  }

  [Fact]
  public void Follow_suit_when_it_can() =>
    Moves(ViewOf([.. PlayingSpades, Played(Cid, "JS")], 3)).Should().AllBeEquivalentTo(new BotMove.Play(Card.Parse("QS")));

  [Fact]
  public void Play_any_of_its_cards_when_leading()
  {
    var view = ViewOf(PlayingSpades, 2);
    var plays = Moves(view).Cast<BotMove.Play>().Select(p => p.Card).ToList();

    plays.Should().OnlyContain(c => view.Hand.Contains(c));
    plays.Distinct().Should().HaveCountGreaterThan(1);
  }

  [Fact]
  public void Make_moves_the_slice_deciders_accept()
  {
    object[][] arranged =
    [
      ReadyToDeal, Bidding, SelectingTrump, AnnHosses(Suit.Spades),
      [.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard), Discarded(Ann, "9D")],
      PlayingSpades, [.. PlayingSpades, Played(Cid, "JS")],
    ];

    foreach (var events in arranged)
    {
      var game = Given(events);
      var seat = game.CurrentSeat!.Value;
      foreach (var seed in Seeds)
      {
        var move = EasyBot.Decide(BotView.For(game, seat)!, new Random(seed));
        BotMoves.Run(move, game.Players.Single(p => p.Seat == seat).Id, game, new Shuffler(new Random(seed)))
          .OfType<IHossError>().Should().BeEmpty($"{move} is legal");
      }
    }
  }
}
