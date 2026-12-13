using Microsoft.Extensions.Logging;
using Polecat;
using Polecat.Services;

namespace Hoss.Telemetry;

/// <summary>
/// One structured log line per game milestone (created, won, a bot seated, a player left), written after the
/// events commit. A Polecat session listener sees every append — a request's or a bot's — in one place.
/// </summary>
public sealed class GameMilestones(ILogger<GameMilestones> log) : IDocumentSessionListener
{
  private readonly ILogger _log = log;

  public Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token) => Task.CompletedTask;

  public Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token) =>
    throw new NotImplementedException();

  /// <summary>Logs <paramref name="data"/> if it is a milestone of the stream <paramref name="streamKey"/>.</summary>
  public void Log(string streamKey, object data) => throw new NotImplementedException();
}
