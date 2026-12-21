using Hoss.Features.Bots;
using Hoss.Realtime;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace Hoss.Tests.Realtime;

public class GameHubShould
{
  [Fact]
  public async Task Add_the_connection_to_the_game_group()
  {
    var groups = new RecordingGroups();
    var hub = new GameHub(null!, new ReactionThrottle(TimeProvider.System), new LessonHolds(TimeProvider.System), new SummaryReadiness(TimeProvider.System)) { Context = new Caller("conn-1"), Groups = groups };

    await hub.JoinGame(4242);

    groups.Added.Should().Equal(("conn-1", "game-4242"));
  }

  private sealed class RecordingGroups : IGroupManager
  {
    public List<(string Connection, string Group)> Added { get; } = [];

    public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
    {
      Added.Add((connectionId, groupName));
      return Task.CompletedTask;
    }

    public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();
  }

  private sealed class Caller(string connectionId) : HubCallerContext
  {
    public override string ConnectionId => connectionId;
    public override string? UserIdentifier => null;
    public override ClaimsPrincipal? User => null;
    public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
    public override IFeatureCollection Features { get; } = new FeatureCollection();
    public override CancellationToken ConnectionAborted => CancellationToken.None;
    public override void Abort() { }
  }
}
