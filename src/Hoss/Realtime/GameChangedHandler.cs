using Hoss.Features;
using Microsoft.AspNetCore.SignalR;
using Polecat;

namespace Hoss.Realtime;

public static class GameChangedHandler
{
  public const string Method = "GameChanged";

  public static Task Handle(GameChanged message, IQuerySession session, IHubContext<GameHub> hub, CancellationToken ct) =>
    throw new NotImplementedException();
}
