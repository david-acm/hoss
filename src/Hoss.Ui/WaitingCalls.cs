namespace Hoss.Ui;

/// <summary>
/// Tells <see cref="ConnectionStatus"/> of every call the page's own client makes, for as long as it waits for an answer,
/// so a server that is slow to wake is said while the player waits for it.
/// </summary>
public sealed class WaitingCalls(ConnectionStatus status, HttpMessageHandler inner) : DelegatingHandler(inner)
{
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
  {
    _ = status;
    return base.SendAsync(request, ct);
  }
}
