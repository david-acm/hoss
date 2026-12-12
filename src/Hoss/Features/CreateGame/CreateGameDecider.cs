using static Hoss.Domain.HossEvents;

namespace Hoss.Features.CreateGame;

public static class CreateGameDecider
{
  public static IReadOnlyList<object> Decide(CreateGame command) => [new V1.GameCreated(command.GameId)];
}
