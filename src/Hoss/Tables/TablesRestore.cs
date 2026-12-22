using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Polecat;

namespace Hoss.Tables;

public sealed class TablesRestore(IDocumentStore store, TablesInPlay tables, IConfiguration configuration, ILogger<TablesRestore> log) : IHostedService
{
  public Task StartAsync(CancellationToken cancellationToken) => throw new NotImplementedException($"{store} {tables} {configuration} {log}");

  public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
