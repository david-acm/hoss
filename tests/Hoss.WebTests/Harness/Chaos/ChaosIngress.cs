using System.Runtime.CompilerServices;
using Alba;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The players' way in: an <see cref="HttpMessageHandler"/> that sends each request to the host <paramref name="server"/>
/// names <em>at the time of the request</em>, in memory (the Alba <c>TestServer</c>; no sockets, no ports). Like the
/// ingress in front of the real app, it outlives the host behind it: after <see cref="ChaosAppFixture.RestartAsync"/>
/// the same player's next request (or SignalR reconnect) reaches the new host. A player pinned to one instance
/// (<see cref="ChaosAppFixture.StartSecondInstanceAsync"/>) gets an ingress that always names that instance.
/// Cheap to create: SignalR disposes the handler it is given, so every connection gets its own.
/// </summary>
public sealed class ChaosIngress(Func<IAlbaHost> server) : HttpMessageHandler
{
  /// <summary>The base address every client uses: what <c>NavigationManager.BaseUri</c> is in the app.</summary>
  public static readonly Uri BaseAddress = new("http://localhost/");

  private static readonly ConditionalWeakTable<IAlbaHost, HttpMessageInvoker> Invokers = new();

  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
  {
    var host = server();
    var invoker = Invokers.GetValue(host, h => new HttpMessageInvoker(h.Server.CreateHandler(), disposeHandler: false));
    return invoker.SendAsync(request, cancellationToken);
  }
}
