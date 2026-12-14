using System.Collections.Concurrent;
using System.Net;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The client side of one player's wire (<c>GameSession</c>'s <see cref="HttpClient"/>): holds the <em>response</em> to a
/// matching request after the server answered (its body buffered, so what it says is fixed while other updates land: a
/// slow network on the way back), or loses it (the server did the work, the player sees a dropped connection or a
/// gateway error). Records every request's status, so a test can check what this player saw.
/// </summary>
public sealed class ClientHttpFaults(HttpMessageHandler inner) : DelegatingHandler(inner)
{
  private readonly ConcurrentQueue<Fault> _faults = new();
  private readonly ConcurrentQueue<ChaosExchange> _exchanges = new();

  /// <summary>Holds the response to the next request that matches, once the server has answered it.</summary>
  public ChaosHold HoldResponse(Func<HttpRequestMessage, bool> match)
  {
    var hold = new ChaosHold();
    _faults.Enqueue(new Fault(match, hold, null));
    return hold;
  }

  /// <summary>
  /// The next matching request reaches the server, but its response is lost: with no <paramref name="status"/> the
  /// call throws <see cref="HttpRequestException"/> (the connection dropped); with one, the player gets that status
  /// (a gateway's 502, say) and an empty body.
  /// </summary>
  public void LoseResponse(Func<HttpRequestMessage, bool> match, HttpStatusCode? status = null) =>
    _faults.Enqueue(new Fault(match, null, status ?? (HttpStatusCode)0));

  /// <summary>Every request this player sent, with the status it saw (0 for a dropped connection), in send order.</summary>
  public IReadOnlyList<ChaosExchange> Exchanges => [.. _exchanges];

  public static Func<HttpRequestMessage, bool> GameRead(int gameId) =>
    r => r.Method == HttpMethod.Get && r.RequestUri!.AbsolutePath == $"/api/games/{gameId}";

  /// <summary>A command to a seat's route ending in <paramref name="segment"/> (<c>cards</c>, <c>bids</c>, <c>ready</c>, ...).</summary>
  public static Func<HttpRequestMessage, bool> Command(string segment) =>
    r => r.Method == HttpMethod.Post && r.RequestUri!.AbsolutePath.EndsWith($"/{segment}", StringComparison.Ordinal);

  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
  {
    var line = $"{request.Method} {request.RequestUri!.AbsolutePath}";
    var fault = Take(request);
    HttpResponseMessage response;
    try
    {
      response = await base.SendAsync(request, ct);
    }
    catch
    {
      _exchanges.Enqueue(new ChaosExchange(line, 0));
      throw;
    }

    if (fault?.Hold is { } hold)
    {
      await response.Content.LoadIntoBufferAsync(ct);
      await hold.WaitAsync(ct);
    }

    if (fault?.Lose is { } lost)
    {
      response.Dispose();
      _exchanges.Enqueue(new ChaosExchange(line, lost));
      if (lost == 0)
        throw new HttpRequestException($"Injected: the response to {line} was lost");
      return new HttpResponseMessage(lost) { RequestMessage = request, Content = new ByteArrayContent([]) };
    }

    _exchanges.Enqueue(new ChaosExchange(line, response.StatusCode));
    return response;
  }

  private Fault? Take(HttpRequestMessage request)
  {
    lock (_faults)
    {
      var fault = _faults.FirstOrDefault(f => !f.Taken && f.Match(request));
      if (fault is not null)
        fault.Taken = true;
      return fault;
    }
  }

  private sealed record Fault(Func<HttpRequestMessage, bool> Match, ChaosHold? Hold, HttpStatusCode? Lose)
  {
    public bool Taken { get; set; }
  }
}

/// <summary>One request and the status that came back for it (0: no response).</summary>
public sealed record ChaosExchange(string Request, HttpStatusCode Status);
