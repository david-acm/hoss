using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.DealHand;

namespace Hoss.Features.Bots;

/// <summary>
/// Plays a <see cref="BotMove"/> through the decider of the slice a human's request would run. The one
/// place a feature calls other slices (docs/decisions/0003-bots.md): bots obey exactly the human rules.
/// </summary>
public static class BotMoves
{
  public static IReadOnlyList<object> Run(BotMove move, PlayerId player, HossGame game, Shuffler shuffler) =>
    throw new NotImplementedException();
}
