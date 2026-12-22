using Hoss.Domain;
using Polecat;
using Polecat.Services;

namespace Hoss.Tables;

public sealed class TablesInPlay(TimeProvider clock) : IDocumentSessionListener
{
  public static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(5);

  public static readonly TimeSpan StartingFor = TimeSpan.FromSeconds(30);

  public TimeProvider Clock => clock;

  public int Count => throw new NotImplementedException();

  public bool TryOpen(GameId game, int limit) => throw new NotImplementedException();

  public void Saw(string streamKey, object data) => throw new NotImplementedException();

  public void Restore(HossGame game) => throw new NotImplementedException();

  public Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token) => Task.CompletedTask;

  public Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token) => Task.CompletedTask;
}
