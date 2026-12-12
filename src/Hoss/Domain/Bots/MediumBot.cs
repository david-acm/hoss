namespace Hoss.Domain.Bots;

/// <summary>
/// The Medium strategy. Placeholder: until its heuristics are written it plays like <see cref="EasyBot"/>.
/// Keep it a pure function of the view (one method per <see cref="BotDecision"/> is a good shape), and pick
/// only among the view's legal options (<see cref="BotView.LegalBids"/>, <see cref="BotView.LegalPlays"/>).
/// </summary>
public static class MediumBot
{
  public static BotMove Decide(BotView view, Random rng) => EasyBot.Decide(view, rng);
}
