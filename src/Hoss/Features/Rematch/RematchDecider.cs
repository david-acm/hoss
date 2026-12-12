using Hoss.Domain;

namespace Hoss.Features.Rematch;

public static class RematchDecider
{
  public static IReadOnlyList<object> Decide(Rematch command, HossGame state) => throw new NotImplementedException();

  public static IReadOnlyList<object> NewGame(HossGame finished, GameId newGameId) => throw new NotImplementedException();
}
