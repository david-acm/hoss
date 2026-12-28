using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.SubmitFeedback;

namespace Hoss.Ui;

/// <summary>
/// The feedback calls, one per circuit (scoped): a player's note (<c>Layout/FeedbackButton</c>) and the owner's inbox
/// (<c>Pages/FeedbackInbox</c>). It keeps nothing and never throws for a lost connection.
/// </summary>
public sealed class FeedbackClient(VisitClient client)
{
  /// <summary>
  /// Sends the player's feedback (<c>POST api/feedback</c>). Returns whether the server stored it: the form
  /// shows its own failure.
  /// </summary>
  public async Task<bool> SendFeedbackAsync(SubmitFeedback feedback, CancellationToken ct = default)
  {
    try
    {
      using var response = await client.Http.PostAsJsonAsync("api/feedback", feedback with { VisitId = client.VisitId }, ct);
      return response.IsSuccessStatusCode;
    }
    catch (Exception e) when (VisitClient.Dropped(e))
    {
      return false;
    }
  }

  /// <summary>
  /// One page of the owner's feedback inbox (<c>GET api/feedback</c>), opened with <paramref name="key"/> in the
  /// <see cref="InboxKey.Header"/> header. Null for anything but a page of notes: a wrong key, an inbox that is off, no server.
  /// </summary>
  public async Task<FeedbackInboxResponse?> ReadFeedbackInboxAsync(string key, int page, FeedbackCategory? category, CancellationToken ct = default)
  {
    using var request = new HttpRequestMessage(HttpMethod.Get, category is { } only ? $"api/feedback?page={page}&category={only}" : $"api/feedback?page={page}");
    request.Headers.Add(InboxKey.Header, key);
    try
    {
      using var response = await client.Http.SendAsync(request, ct);
      return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<FeedbackInboxResponse>(ct) : null;
    }
    catch (Exception e) when (VisitClient.Dropped(e))
    {
      return null;
    }
  }
}
