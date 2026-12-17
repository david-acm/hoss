using Hoss.DataRequests;
using JasperFx.CommandLine;

namespace Hoss.Web.DataRequests;

/// <summary>The remove-feedback command's flags (docs/data-requests.md).</summary>
public sealed class RemoveFeedbackInput : NetCoreInput
{
  [Description("The note's id, as the feedback inbox shows it")]
  [FlagAlias("id")]
  public string IdFlag { get; set; } = "";

  [Description("Say whether the note exists, and change nothing")]
  [FlagAlias("dry-run")]
  public bool DryRunFlag { get; set; }
}

/// <summary>
/// <c>remove-feedback --id &lt;guid&gt; [--dry-run]</c>: one feedback note deleted for good (<see cref="FeedbackRemoval"/>). No
/// HTTP endpoint: the owner runs it in the container (docs/data-requests.md). Prints the id only, never the note.
/// </summary>
[Description("Delete one feedback note for good (docs/data-requests.md)", Name = "remove-feedback")]
public sealed class RemoveFeedbackCommand : JasperFxAsyncCommand<RemoveFeedbackInput>
{
  public override async Task<bool> Execute(RemoveFeedbackInput input)
  {
    if (!Guid.TryParse(input.IdFlag, out var id))
    {
      await Console.Out.WriteLineAsync("Give --id <the note's id>.");
      return false;
    }

    using var host = input.BuildHost();
    var removal = host.Services.GetRequiredService<FeedbackRemoval>();
    return await removal.RemoveAsync(id, input.DryRunFlag, Console.Out) is FeedbackRemovalResult.Removed or FeedbackRemovalResult.DryRun;
  }
}
