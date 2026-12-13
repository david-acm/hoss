using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.PlayCard;

// Ann (NS, seat 0) goes alone with Spades trump and skips the exchange; her partner Cid (seat 2) sits out, so tricks have three
// cards and Ann, the bid winner, leads (decision 11). Owner decision 12: the first trick the defenders take ends a lone hand
// at once.
public class PlayCardHossDeciderShould
{
  private static IReadOnlyList<object> PlayCard(HossGame state, PlayerId player, string card) =>
    Hoss.Features.PlayCard.PlayCardDecider.Decide(new Hoss.Features.PlayCard.PlayCard(player, Card.Parse(card)), state);

  /// <summary>Ann holds the four top trumps and AH: she can take all six.</summary>
  private static readonly IReadOnlyDictionary<Seat, IReadOnlyList<Card>> StrongAnn = new Dictionary<Seat, IReadOnlyList<Card>>
  {
    [new Seat(0)] = Cards("JS JC AS KS QS AH"),
    [new Seat(1)] = Cards("10S KH QH AC KC AD"),
    [new Seat(2)] = Cards("9H 9C JD 10D 9D QD"),
    [new Seat(3)] = Cards("9S JH 10H QC 10C KD"),
  };

  /// <summary>Ann takes all six tricks.</summary>
  private static readonly V1.CardPlayed[][] AllSix =
  [
    [Played(Ann, "JS"), Played(Bob, "10S"), Played(Dee, "9S")],
    [Played(Ann, "AS"), Played(Bob, "KH"), Played(Dee, "JH")],
    [Played(Ann, "JC"), Played(Bob, "QH"), Played(Dee, "10H")],
    [Played(Ann, "KS"), Played(Bob, "AC"), Played(Dee, "QC")],
    [Played(Ann, "QS"), Played(Bob, "KC"), Played(Dee, "10C")],
    [Played(Ann, "AH"), Played(Bob, "AD"), Played(Dee, "KD")],
  ];

  /// <summary>As <see cref="StrongAnn"/>, but Ann holds 9H instead of AH, which Bob holds: her hearts lose.</summary>
  private static readonly IReadOnlyDictionary<Seat, IReadOnlyList<Card>> WeakHeartAnn = new Dictionary<Seat, IReadOnlyList<Card>>
  {
    [new Seat(0)] = Cards("JS JC AS KS QS 9H"),
    [new Seat(1)] = Cards("10S AH QH AC KC AD"),
    [new Seat(2)] = Cards("10H 9C JD 10D 9D QD"),
    [new Seat(3)] = Cards("9S KH JH QC 10C KD"),
  };

  /// <summary>Ann takes the first four tricks on trumps, then leads her 9H into Bob's AH.</summary>
  private static readonly V1.CardPlayed[][] LostFifth =
  [
    [Played(Ann, "JS"), Played(Bob, "10S"), Played(Dee, "9S")],
    [Played(Ann, "AS"), Played(Bob, "QH"), Played(Dee, "JH")],
    [Played(Ann, "JC"), Played(Bob, "AC"), Played(Dee, "QC")],
    [Played(Ann, "KS"), Played(Bob, "KC"), Played(Dee, "10C")],
    [Played(Ann, "9H"), Played(Bob, "AH"), Played(Dee, "KH")],
  ];

  private static readonly Seat AnnSeat = new(0);

  /// <summary>Ann hosses over the deal <paramref name="hands"/> (after <paramref name="before"/>), names Spades and skips the exchange.</summary>
  private static object[] AnnAlone(IReadOnlyDictionary<Seat, IReadOnlyList<Card>> hands, params object[] before) =>
  [
    .. ReadyToDeal, .. before, new V1.HandDealt(1, new Seat(1), hands),
    Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Hoss), Placed(Bob, Bid.Pass),
    new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, new Seat(2)), new V1.TrumpSelected(Ann, Suit.Spades),
    Asked(Ann, PartnerCardRequest.Skip),
  ];

  private static object[] Tricks(V1.CardPlayed[][] tricks, int count, Seat winner) =>
    [.. tricks.Take(count).SelectMany(t => t.Cast<object>().Append(new V1.TrickWon(winner)))];

  /// <summary>Ann alone with <see cref="WeakHeartAnn"/>, the first <paramref name="tricks"/> of <see cref="LostFifth"/> taken, then <paramref name="cards"/> of the next.</summary>
  private static HossGame Weak(int tricks, int cards, params object[] before) => Given(
  [
    .. AnnAlone(WeakHeartAnn, before), .. Tricks(LostFifth, tricks, AnnSeat), .. LostFifth[tricks].Take(cards),
  ]);

  /// <summary>Ann alone with <see cref="StrongAnn"/>: five tricks taken and two cards of the sixth played.</summary>
  private static HossGame LastCardOfAllSix(params object[] before) => Given(
  [
    .. AnnAlone(StrongAnn, before), .. Tricks(AllSix, 5, AnnSeat), .. AllSix[5].Take(2),
  ]);

  [Fact]
  public void Complete_a_trick_with_the_third_card() =>
    PlayCard(Weak(0, 2), Dee, "9S").Should().Equal(Played(Dee, "9S"), new V1.TrickWon(AnnSeat));

  // Owner decision 11 (2026-12-13): the lone player won the bid, so they lead once the exchange is answered.
  [Fact]
  public void Let_only_the_lone_player_lead_the_first_trick() =>
    PlayCard(Given(AnnAlone(StrongAnn)), Dee, "9S").Should().Equal(new NotYourTurn(Dee, AnnSeat));

  [Fact]
  public void Never_ask_the_partner_who_sits_out_to_play() =>
    PlayCard(Weak(4, 1), Cid, "10H").Should().Equal(new NotYourTurn(Cid, new Seat(1)));

  [Fact]
  public void Play_on_while_the_lone_player_takes_every_trick() =>
    PlayCard(Weak(3, 2), Dee, "10C").Should().Equal(Played(Dee, "10C"), new V1.TrickWon(AnnSeat));

  [Fact]
  public void Set_a_hoss_at_once_when_the_defenders_take_the_first_trick() =>
    PlayCard(Given([.. AnnAlone(WeakHeartAnn), Played(Ann, "9H"), Played(Bob, "AH")]), Dee, "KH").Should().Equal(
      Played(Dee, "KH"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0)));

  [Fact]
  public void Set_a_hoss_at_once_when_the_defenders_take_the_fifth_trick() =>
    PlayCard(Weak(4, 2), Dee, "KH").Should().Equal(
      Played(Dee, "KH"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0)));

  [Fact]
  public void Score_12_for_a_hoss_that_takes_all_six_tricks() =>
    PlayCard(LastCardOfAllSix(), Dee, "KD").Should().Equal(
      Played(Dee, "KD"), new V1.TrickWon(AnnSeat), new V1.HandScored(Team.NorthSouth, 12, new GameScore(12, 0)));

  [Fact]
  public void Win_the_game_when_a_hoss_that_takes_all_six_reaches_31() =>
    PlayCard(LastCardOfAllSix(new V1.HandScored(Team.NorthSouth, 20, new GameScore(20, 25))), Dee, "KD").Should().Equal(
      Played(Dee, "KD"), new V1.TrickWon(AnnSeat),
      new V1.HandScored(Team.NorthSouth, 12, new GameScore(32, 25)), new V1.GameWon(Team.NorthSouth));

  [Fact]
  public void Not_end_the_game_when_a_hoss_is_set_early_even_with_both_teams_near_31() =>
    PlayCard(Weak(4, 2, new V1.HandScored(Team.EastWest, 30, new GameScore(30, 30))), Dee, "KH").Should().Equal(
      Played(Dee, "KH"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.NorthSouth, -12, new GameScore(18, 30)));

  // Bob (the dealer, EW) overcalls Cid's Hoss with a Double Hoss and goes alone; Dee sits out and Bob leads (rule 5, decision 11).
  [Fact]
  public void Set_a_double_hoss_at_once_when_the_defenders_take_a_trick() =>
    PlayCard(Given(
      [
        .. Bidding, Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss), new V1.BiddingWon(Bob, Bid.DoubleHoss),
        new V1.PlayingAlone(Bob, new Seat(3)), new V1.TrumpSelected(Bob, Suit.Spades), Asked(Bob, PartnerCardRequest.Skip),
        Played(Bob, "10S"), Played(Cid, "JS"),
      ]), Ann, "9S").Should().Equal(
      Played(Ann, "9S"), new V1.TrickWon(new Seat(2)), new V1.HandScored(Team.EastWest, -24, new GameScore(0, -24)));
}
