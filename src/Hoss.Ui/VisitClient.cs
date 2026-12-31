using Hoss.Features.Usage;

namespace Hoss.Ui;

/// <summary>
/// This visit's HTTP client, one per page load (a circuit) or app launch (scoped): every class that calls the API sends
/// through it, so every call carries the visit's id and this device's once it is known. The seat's token is not here:
/// only <see cref="GameSession"/>'s own calls carry it. Not disposed with the page: a call still on its way as the player leaves goes out.
/// </summary>
public sealed class VisitClient
{
  public VisitClient(HttpClient http)
  {
    Http = http;
    Send(Visit.Header, VisitId);
  }

  public HttpClient Http { get; }

  /// <summary>
  /// This visit's random id (<see cref="Visit"/>): new for each page load or app launch, never derived from anything about
  /// the player and never stored. Every call sends it in <see cref="Visit.Header"/>.
  /// </summary>
  public Guid VisitId { get; } = Guid.NewGuid();

  /// <summary>Sends <paramref name="device"/> (<see cref="Device"/>) with every call from now on (<c>Layout/VisitKeeper</c>).</summary>
  public void UseDevice(Guid device) => Send(Device.Header, device);

  /// <summary>
  /// Whether a call got no answer because the connection dropped or the network let it hang until the client gave up
  /// (HttpClient's timeout, a <see cref="TaskCanceledException"/>: issue 332), rather than the caller cancelling it.
  /// </summary>
  internal static bool Dropped(Exception e) =>
    e is HttpRequestException || (e is TaskCanceledException && e.InnerException is TimeoutException);

  private void Send(string header, Guid id)
  {
    Http.DefaultRequestHeaders.Remove(header);
    Http.DefaultRequestHeaders.Add(header, id.ToString());
  }
}
