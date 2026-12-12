using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ReadyUp;

public static class ReadyUpDecider
{
  public static IReadOnlyList<object> Decide(ReadyUp command, HossGame state) =>
    state.Player(command.PlayerId) switch
    {
      null => [new PlayerNotInGame(command.PlayerId)],
      { Ready: true } => [new PlayerAlreadyReady(command.PlayerId)],
      _ => [new V1.PlayerReady(command.PlayerId)],
    };
}
