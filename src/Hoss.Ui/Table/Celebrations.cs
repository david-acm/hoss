using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>One card a celebration throws (the fountain, the victory fan): its short text ("J♠") and whether it is red.</summary>
public sealed record CelebrationCard(string Text, bool Red);

/// <summary>
/// A celebration to play: <paramref name="Name"/> is one of <see cref="Celebrations.BigWins"/> or
/// <see cref="Celebrations.GameWins"/>, <paramref name="Label"/> the seal's word ("HOSS!"; empty for the game's),
/// <paramref name="Cards"/> the hand's best cards it may throw, <paramref name="Hand"/> the hand it is for.
/// </summary>
public sealed record CelebrationCue(string Name, string Label, IReadOnlyList<CelebrationCard> Cards, int Hand);

/// <summary>
/// The special celebrations, kept rare: only for a big win (your Hoss or Double Hoss made, theirs set, the lead swinging
/// to you), a hand that came down to its deciding card and went your way (issue 372), and winning the game; never for a loss. Chosen at random among their list but never the one shown last,
/// seeded by the moment (<see cref="Reactions.Seed"/>) so tests can pin it.
/// </summary>
public static class Celebrations
{
  /// <summary>The big-win celebrations, over the felt: Seal slam, Brass burst, Card fountain, Team fireworks, Felt shine, Crown drop.</summary>
  public static IReadOnlyList<string> BigWins { get; } = ["stamp", "burst", "fountain", "fireworks", "shine", "crown"];

  /// <summary>The game-won celebrations, on the game-won screen: Crown rain, Victory fan, Fireworks finale.</summary>
  public static IReadOnlyList<string> GameWins { get; } = ["trophy", "fan", "finale"];

  /// <summary>The celebration for the change, or null; <paramref name="last"/> is the one shown last (never repeated).</summary>
  public static CelebrationCue? For(TableView? before, TableView after, string? last)
  {
    if (Impact.For(before, after) is not { Side: Side.Good } impact || after.Game.LastHand is not { } hand)
      return null;
    // A hand that came down to its deciding card (issue 372) celebrates too when it went your way.
    var thrilling = before is not null && Thrill.Decides(before);
    if (impact.Tier is not (Tier.Big or Tier.Game) && !thrilling)
      return null;

    var game = impact.Tier == Tier.Game;
    var seed = Reactions.Seed(after.Game.GameId, hand.HandNumber, CelebrationMoment, Reactions.CentreKey,
      game ? ReactionKind.GameWon : ReactionKind.BigSwing);
    var name = Pick(game ? GameWins : BigWins, seed, last);
    var label = game ? "" : impact.Tier == Tier.Big ? LabelOf(hand, after.Us) : hand.BiddingTeam == after.Us ? "MADE IT!" : "SET 'EM!";
    return new(name, label, CardsOf(hand.Trump), hand.HandNumber);
  }

  /// <summary>One of <paramref name="list"/> for <paramref name="seed"/>, never <paramref name="last"/>.</summary>
  public static string Pick(IReadOnlyList<string> list, uint seed, string? last)
  {
    var choices = list.Where(name => name != last).ToList();
    return choices[(int)(seed % (uint)choices.Count)];
  }

  // The celebration's own slot in the moment's seed (the reactions use 0-6 for tricks, 100+ bids, 200 hand, 300 game).
  private const int CelebrationMoment = 400;

  /// <summary>The seal's word: your Hoss made, theirs set, or the lead swinging your way.</summary>
  private static string LabelOf(Features.GetGame.HandResultView hand, Team us) => hand.WinningBid.Bid switch
  {
    Bid.Hoss or Bid.DoubleHoss when hand.BiddingTeam != us => "SET 'EM!",
    Bid.Hoss => "HOSS!",
    Bid.DoubleHoss => "DOUBLE HOSS!",
    _ => "SWING!",
  };

  /// <summary>The hand's best cards in its trump: the right bar, the left bar, then ace, king, queen and ten.</summary>
  private static IReadOnlyList<CelebrationCard> CardsOf(Suit trump) =>
  [
    .. new[]
    {
      new Card(Rank.Jack, trump), new Card(Rank.Jack, Trumps.SameColour(trump)), new Card(Rank.Ace, trump),
      new Card(Rank.King, trump), new Card(Rank.Queen, trump), new Card(Rank.Ten, trump),
    }.Select(card => new CelebrationCard(CardText.Short(card), CardText.IsRed(card.Suit))),
  ];
}
