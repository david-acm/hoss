using Hoss.Domain;
using Hoss.Features.FeedbackInbox;
using Polecat;

namespace Hoss.DataRequests;

/// <summary>What a feedback removal did.</summary>
public enum FeedbackRemovalResult { Removed, DryRun, NotFound }

/// <summary>
/// Deletes one feedback note for good on request (docs/data-requests.md; owner decision), run by the
/// <c>remove-feedback</c> command, never over HTTP: its <c>feedback-{id}</c> stream is tombstoned (the events and the
/// stream row are deleted, not archived) and its <see cref="FeedbackNote"/> inbox document deleted, in one commit. The
/// report names the note's id only, never its text.
/// </summary>
public sealed class FeedbackRemoval(IDocumentStore store)
{
  public async Task<FeedbackRemovalResult> RemoveAsync(Guid feedbackId, bool dryRun, TextWriter output, CancellationToken ct = default)
  {
    var key = FeedbackEvents.StreamKeyFor(feedbackId);
    await using var session = store.LightweightSession();
    var state = await session.Events.FetchStreamStateAsync(key, ct);
    var note = await session.LoadAsync<FeedbackNote>(key, ct);
    if (state is null && note is null)
    {
      await output.WriteLineAsync($"Feedback {feedbackId}: not found. Nothing changed.");
      return FeedbackRemovalResult.NotFound;
    }

    if (dryRun)
    {
      await output.WriteLineAsync($"Feedback {feedbackId}: found. Dry run: nothing changed.");
      return FeedbackRemovalResult.DryRun;
    }

    if (state is not null)
      session.Events.TombstoneStream(key);
    session.Delete<FeedbackNote>(key);
    await session.SaveChangesAsync(ct);
    await output.WriteLineAsync($"Feedback {feedbackId}: deleted.");
    return FeedbackRemovalResult.Removed;
  }
}
