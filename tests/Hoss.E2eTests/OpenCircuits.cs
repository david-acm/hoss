using System.Collections.Concurrent;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Hoss.E2eTests;

/// <summary>
/// The Blazor circuits the local host holds: every page a browser has open, and every page that went without saying so,
/// which the server keeps for three minutes in case it comes back.
/// </summary>
public sealed class OpenCircuits : CircuitHandler
{
  private readonly ConcurrentDictionary<string, bool> _open = new();

  public IReadOnlyCollection<string> Ids => [.. _open.Keys];

  public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
  {
    _open[circuit.Id] = true;
    return Task.CompletedTask;
  }

  public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
  {
    _open.TryRemove(circuit.Id, out _);
    return Task.CompletedTask;
  }
}
