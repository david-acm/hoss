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
public sealed class ChaosIngress(Func<IAlbaHost> server, ChaosOutage? outage = null) : HttpMessageHandler
{
  /// <summary>The base address every client uses: what <see cref="Hoss.Ui.ApiAddress"/> is in the app.</summary>
  public static readonly Uri BaseAddress = new("http://localhost/");

  private static readonly ConditionalWeakTable<IAlbaHost, HttpMessageInvoker> Invokers = new();

  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
  {
    IAlbaHost host;
    try
    {
      host = server();
    }
    catch (ChaosOutageException)
    {
      return Task.FromException<HttpResponseMessage>(outage?.Refuse(request) ?? new HttpRequestException("Injected: the app is unreachable"));
    }

    if (outage?.Breaks(request) == true)
      return Task.FromException<HttpResponseMessage>(outage.Refuse(request));

    return SendToAsync(host, request, cancellationToken);
  }

  /// <summary>
  /// A request that reaches a host while it stops (a restart or a kill in between the lookup and the send) fails as a
  /// dropped connection does through a real ingress, not with the test server's <see cref="ObjectDisposedException"/>.
  /// </summary>
  private static async Task<HttpResponseMessage> SendToAsync(IAlbaHost host, HttpRequestMessage request, CancellationToken cancellationToken)
  {
    try
    {
      var invoker = Invokers.GetValue(host, h => new HttpMessageInvoker(h.Server.CreateHandler(), disposeHandler: false));
      return await invoker.SendAsync(request, cancellationToken);
    }
    catch (ObjectDisposedException stopped)
    {
      throw new HttpRequestException("The host behind the ingress has stopped", stopped);
    }
  }
}

/// <summary>Thrown by an ingress's host lookup while a <see cref="ChaosOutage"/> is on; the ingress turns it into a refused request.</summary>
public sealed class ChaosOutageException() : Exception("Injected: the app is unreachable");
