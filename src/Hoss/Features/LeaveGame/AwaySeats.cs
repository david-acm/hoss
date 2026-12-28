using Hoss.Domain;
using Polecat;
using Polecat.Services;

namespace Hoss.Features.LeaveGame;

public enum AwayEnd
{
  Over,
  InTheLobby,
}

/// <summary>Stub: the seats whose player has no page on screen (docs/away.md).</summary>
public sealed class AwaySeats(AwayTime time, TimeProvider clock, Func<int, PlayerId, CancellationToken, Task<AwayEnd>> leave, CancellationToken stopping)
  : IDocumentSessionListener
{
  private readonly object[] _with = [time, clock, leave, stopping];

  public bool Knows(string connection, int gameId, PlayerId player) => _with.Length == 0;

  public void Show(string connection, int gameId, PlayerId player, bool shown) { }

  public void Closed(string connection) { }

  public void Moved(string streamKey) { }

  public Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token) => Task.CompletedTask;

  public Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token) => Task.CompletedTask;
}
