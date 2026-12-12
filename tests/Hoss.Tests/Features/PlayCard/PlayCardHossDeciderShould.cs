using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.PlayCard;

// Ann (NS, seat 0) goes alone with Spades trump; her partner Cid (seat 2) sits out, so tricks have three
// cards and Dee (seat 3) leads — the seat after the dealer (Bob) is Cid's (rule 11).
public class PlayCardHossDeciderShould
{
  private static IReadOnlyList<object> PlayCard(HossGame state, PlayerId player, string card) =>
    Hoss.Features.PlayCard.PlayCardDecider.Decide(new Hoss.Features.PlayCard.PlayCard(player, Card.Parse(card)), state);

  private static readonly object[] AnnHosses =
  [
    .. Bidding, Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Hoss),
    new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, new Seat(2)), new V1.TrumpSelected(Ann, Suit.Spades),
  ];

  // Ann takes tricks 2 and 3 only, so the Hoss is set.
  private static readonly V1.CardPlayed[][] Tricks =
  [
    [Played(Dee, "AH"), Played(Ann, "JH"), Played(Bob, "QH")],
    [Played(Dee, "AC"), Played(Ann, "KS"), Played(Bob, "QC")],
    [Played(Ann, "JC"), Played(Bob, "10S"), Played(Dee, "QS")],
    [Played(Ann, "9S"), Played(Bob, "AS"), Played(Dee, "10C")],
    [Played(Bob, "AD"), Played(Dee, "QD"), Played(Ann, "KD")],
    [Played(Bob, "10D"), Played(Dee, "10H"), Played(Ann, "9D")],
  ];

  private static readonly Seat[] Winners = [new(3), new(0), new(0), new(1), new(1), new(1)];

  private static HossGame Playing(int tricks, int cards) => Given(
  [
    .. AnnHosses,
    .. Tricks.Take(tricks).SelectMany((t, i) => t.Cast<object>().Append(new V1.TrickWon(Winners[i]))),
    .. Tricks[tricks].Take(cards),
  ]);

  [Fact]
  public void Complete_a_trick_with_the_third_card() =>
    PlayCard(Playing(0, 2), Bob, "QH").Should().Equal(Played(Bob, "QH"), new V1.TrickWon(new Seat(3)));

  [Fact]
  public void Never_ask_the_partner_who_sits_out_to_play() =>
    PlayCard(Playing(5, 1), Cid, "9H").Should().Equal(new NotYourTurn(Cid, new Seat(3)));

  [Fact]
  public void Score_a_set_hoss_as_minus_12_for_the_lone_players_team() =>
    PlayCard(Playing(5, 2), Ann, "9D").Should().Equal(
      Played(Ann, "9D"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0)));
}
