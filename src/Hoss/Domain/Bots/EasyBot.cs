namespace Hoss.Domain.Bots;

/// <summary>
/// The Easy strategy: a careless beginner. Every move is a random legal one. Bids are weighted towards the
/// low end (Pass most often, Five and Six never unless nothing else is legal, a Hoss now and then): bidding
/// uniformly would make a table of beginners go set nearly every hand, and their games would never reach 31. The one thing
/// it never does is take its partner's Hoss or Double Hoss over: a random Double Hoss would lose a person their hand, and 24.
/// </summary>
public static class EasyBot
{
  public static BotMove Decide(BotView view, Random rng) => view.Decision switch
  {
    BotDecision.Deal => new BotMove.Deal(),
    BotDecision.Bid when view.PartnerGoesAlone => new BotMove.Bid(Domain.Bid.Pass),
    BotDecision.Bid => new BotMove.Bid(Weighted(view.LegalBids, BidWeight, rng)),
    BotDecision.NameTrump => new BotMove.NameTrump(Pick(Enum.GetValues<Suit>(), rng)),
    BotDecision.AskPartner => Ask(view, rng),
    BotDecision.GiveCard => new BotMove.GiveCard(Pick(view.Hand, rng)),
    BotDecision.Play => new BotMove.Play(Pick(view.LegalPlays, rng)),
    _ => throw new ArgumentOutOfRangeException(nameof(view), view.Decision, "No move for this decision."),
  };

  /// <summary>Skip, "your best card" or "your best &lt;suit&gt;" (each suit), with a random discard when asking.</summary>
  private static BotMove Ask(BotView view, Random rng)
  {
    BotMove.AskPartner[] answers =
    [
      new(PartnerCardRequest.Skip, null, null),
      new(PartnerCardRequest.BestCard, null, null),
      .. Enum.GetValues<Suit>().Select(suit => new BotMove.AskPartner(PartnerCardRequest.BestOf, suit, null)),
    ];
    var answer = Pick(answers, rng);
    return answer.Request == PartnerCardRequest.Skip ? answer : answer with { Discard = Pick(view.Hand, rng) };
  }

  private static int BidWeight(Bid bid) => bid switch
  {
    Bid.Pass => 100,
    Bid.One or Bid.Two => 40,
    Bid.Three => 20,
    Bid.Four => 4,
    Bid.DoubleHoss => 10,
    Bid.Hoss => 1,
    _ => 0,   // Five and Six: only if nothing else were legal (never, in practice)
  };

  private static T Pick<T>(IReadOnlyList<T> options, Random rng) =>
    options.Count > 0 ? options[rng.Next(options.Count)] : throw new InvalidOperationException("Nothing to choose from.");

  /// <summary>A random option, each as likely as its weight; uniform if every weight is 0.</summary>
  private static T Weighted<T>(IReadOnlyList<T> options, Func<T, int> weight, Random rng)
  {
    var total = options.Sum(weight);
    if (total == 0)
      return Pick(options, rng);

    var roll = rng.Next(total);
    foreach (var option in options)
    {
      roll -= weight(option);
      if (roll < 0)
        return option;
    }
    throw new InvalidOperationException("Unreachable: the roll is below the total weight.");
  }
}
