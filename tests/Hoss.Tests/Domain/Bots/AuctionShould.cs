using Hoss.Domain;
using Hoss.Domain.Bots;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Domain.Bots;

/// <summary>
/// How Hard reads the bids so far when it guesses the hands it cannot see (<see cref="Auction"/>). As in
/// <see cref="HardBotShould"/>, the guessing seat is 2: its partner is seat 0, the opponents seats 1 (Right) and 3 (Left).
/// A guess "misfits" a bid when the seat's hand, by <see cref="HandStrength"/>, is far from what the bid says.
/// </summary>
public class AuctionShould
{
  private static readonly Seat Me = new(2);
  private static readonly Seat Partner = new(0);
  private static readonly Seat Left = new(3);
  private static readonly Seat Right = new(1);

  /// <summary>Both bars and three more spades and an ace: about five tricks with spades trump, no trick it need lose.</summary>
  private const string Strong = "JS JC AS KS QS AH";

  /// <summary>No trump worth naming and no ace: well under a trick.</summary>
  private const string Weak = "9C 10D 9H 10S QC 9D";

  /// <summary>Another strong hand, none of <see cref="Strong"/>'s cards: both red bars, hearts and two side aces.</summary>
  private const string AlsoStrong = "JH JD KH QH AD AC";

  private static PlacedBid By(Seat seat, Bid bid) => new(new PlayerId(seat.Number + 1), seat, bid);

  private static Auction Read(Seat dealer, params PlacedBid[] bids) => Auction.Read(Me, dealer, bids);

  private static int[] Holding(Seat seat, string cards, Seat? other = null, string? otherCards = null)
  {
    var hands = new int[Seat.Count];
    hands[seat.Number] = CardBits.Mask(Cards(cards));
    if (other is { } o)
      hands[o.Number] = CardBits.Mask(Cards(otherCards!));
    return hands;
  }

  [Fact]
  public void Read_nothing_before_anyone_else_bids() =>
    Read(Right, By(Me, Bid.Three)).SaysNothing.Should().BeTrue();

  [Fact]
  public void Find_a_weak_hand_unfit_for_an_opponents_high_bid() =>
    Read(Partner, By(Right, Bid.Five)).Misfit(Holding(Right, Weak)).Should().BePositive();

  [Fact]
  public void Find_a_strong_hand_fit_for_an_opponents_high_bid() =>
    Read(Partner, By(Right, Bid.Five)).Misfit(Holding(Right, Strong)).Should().Be(0);

  [Fact]
  public void Find_a_strong_hand_unfit_for_a_pass() =>
    Read(Right, By(Me, Bid.Two), By(Left, Bid.Pass)).Misfit(Holding(Left, Strong)).Should().BePositive();

  [Fact]
  public void Find_a_weak_hand_fit_for_a_pass() =>
    Read(Right, By(Me, Bid.Two), By(Left, Bid.Pass)).Misfit(Holding(Left, Weak)).Should().Be(0);

  [Fact]
  public void Read_the_partners_bid_as_well_as_the_opponents() =>
    Read(Right, By(Me, Bid.Pass), By(Left, Bid.Pass), By(Partner, Bid.Five)).Misfit(Holding(Partner, Weak)).Should().BePositive();

  [Fact]
  public void Read_a_hoss_as_a_hand_that_can_hardly_lose_a_trick()
  {
    var auction = Read(Partner, By(Right, Bid.Hoss));

    auction.Misfit(Holding(Right, Weak)).Should().BePositive();
    auction.Misfit(Holding(Right, Strong)).Should().Be(0);
  }

  [Fact]
  public void Read_nothing_from_a_dealer_stuck_with_the_bid() =>
    Read(Right, By(Me, Bid.Pass), By(Left, Bid.Pass), By(Partner, Bid.Pass), By(Right, Bid.One)).Misfit(Holding(Right, Weak)).Should().Be(0);

  [Fact]
  public void Read_nothing_from_a_pass_behind_the_partners_bid() =>
    Read(Partner, By(Left, Bid.Four), By(Right, Bid.Pass)).Misfit(Holding(Right, Strong, Left, AlsoStrong)).Should().Be(0);

  [Fact]
  public void Read_nothing_from_a_pass_once_no_number_is_left() =>
    Read(Partner, By(Left, Bid.Six), By(Right, Bid.Pass)).Misfit(Holding(Right, AlsoStrong, Left, Strong)).Should().Be(0);

  /// <summary>An opponent of the caller answers a Hoss after its own bid: the bid still counts, the pass on the Hoss adds nothing.</summary>
  [Fact]
  public void Read_a_seats_own_bid_and_not_its_pass_on_a_hoss()
  {
    PlacedBid[] bids = [By(Left, Bid.Pass), By(Partner, Bid.Pass), By(Right, Bid.Four), By(Me, Bid.Hoss), By(Left, Bid.Pass)];
    var once = Read(Me, bids);
    var twice = Read(Me, [.. bids, By(Right, Bid.Pass)]);

    foreach (var (right, left) in new[] { (Strong, Weak), (Weak, Strong), (Strong, AlsoStrong) })
      twice.Misfit(Holding(Right, right, Left, left)).Should().Be(once.Misfit(Holding(Right, right, Left, left)));
    twice.Misfit(Holding(Right, Weak, Left, Weak)).Should().BePositive("the Four still means a strong hand");
  }

  [Fact]
  public void Deal_an_opponent_who_bid_high_a_strong_hand()
  {
    var mine = CardBits.Mask(Cards("9S 10H KH 9C AD 10D"));
    var auction = Read(Partner, By(Right, Bid.Five));
    var rng = new Random(1);

    double RightsTricks(Action<int[], int, int[]> deal)
    {
      var total = 0.0;
      for (var sample = 0; sample < 40; sample++)
      {
        var hands = new int[Seat.Count];
        hands[Me.Number] = mine;
        deal(hands, CardBits.All & ~mine, [6, 6, 0, 6]);
        var right = CardBits.Indices(hands[Right.Number]).Select(i => CardBits.Cards[i]).ToList();
        total += Enum.GetValues<Suit>().Max(trump => HandStrength.Tricks(right, trump));
      }
      return total / 40;
    }

    var read = RightsTricks((hands, unseen, need) => auction.Deal(hands, unseen, need, rng));
    var blind = RightsTricks((hands, unseen, need) => Guess.Deal(hands, unseen, need, rng));

    read.Should().BeGreaterThan(blind + 1, $"read {read:0.00} tricks, blind {blind:0.00}");
  }

  [Fact]
  public void Deal_every_card_once_while_fitting_the_bids()
  {
    var mine = CardBits.Mask(Cards("9S 10H KH 9C AD 10D"));
    var hands = new int[Seat.Count];
    hands[Me.Number] = mine;

    Read(Partner, By(Right, Bid.Five), By(Left, Bid.Pass)).Deal(hands, CardBits.All & ~mine, [6, 6, 0, 6], new Random(3));

    hands.Select(CardBits.Count).Should().Equal(6, 6, 6, 6);
    hands.Aggregate(0, (all, hand) => all | hand).Should().Be(CardBits.All);
  }
}
