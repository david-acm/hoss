using Polecat;

namespace Hoss.DataRequests;

/// <summary>What a feedback removal did (stub).</summary>
public enum FeedbackRemovalResult { Removed, DryRun, NotFound }

/// <summary>Deletes one feedback note for good (stub).</summary>
public sealed class FeedbackRemoval(IDocumentStore store)
{
  public Task<FeedbackRemovalResult> RemoveAsync(Guid feedbackId, bool dryRun, TextWriter output, CancellationToken ct = default) =>
    throw new NotImplementedException($"{store}");
}
