using Hoss.Features.GetFeatures;

namespace Hoss.Ui;

/// <summary>
/// Tells <see cref="ConnectionStatus"/> of every call the page's own client makes, for as long as it waits for an answer,
/// so a server that is slow to wake is said while the player waits for it (with <see cref="HossFeatures.WaitingMessages"/> on).
/// </summary>
public sealed class WaitingCalls(ConnectionStatus status, FeatureFlags flags, HttpMessageHandler inner) : DelegatingHandler(inner)
{
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
  {
    using var call = flags.IsOn(HossFeatures.WaitingMessages) ? status.Calling() : null;
    return await base.SendAsync(request, ct);
  }
}
