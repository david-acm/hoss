using Hoss.DataRequests;
using JasperFx.CommandLine;

namespace Hoss.Web.DataRequests;

/// <summary>The redact-player command's flags (docs/data-requests.md).</summary>
public sealed class RedactPlayerInput : NetCoreInput
{
  [Description("The game's code, as the person gave it")]
  [FlagAlias("game")]
  public int GameFlag { get; set; }

  [Description("The name they played under (never printed)")]
  [FlagAlias("name")]
  public string NameFlag { get; set; } = "";

  [Description("Show which games and seats would change, and change nothing")]
  [FlagAlias("dry-run")]
  public bool DryRunFlag { get; set; }

  [Description("Also change a game not finished that changed within the last hour")]
  [FlagAlias("force")]
  public bool ForceFlag { get; set; }
}

/// <summary>
/// <c>redact-player --game &lt;code&gt; --name &lt;name&gt; [--dry-run] [--force]</c>: a person's name removed from a game and every
/// game of its rematch chain, shown as the seat from then on (<see cref="PlayerRedaction"/>). No HTTP endpoint: the owner
/// runs it in the container (docs/data-requests.md). Prints game codes and seats only.
/// </summary>
[Description("Remove a person's name from a game and its rematches (docs/data-requests.md)", Name = "redact-player")]
public sealed class RedactPlayerCommand : JasperFxAsyncCommand<RedactPlayerInput>
{
  public override async Task<bool> Execute(RedactPlayerInput input)
  {
    using var host = input.BuildHost();
    return await RunAsync(host.Services, input, Console.Out);
  }

  /// <summary>The command on a host's services: checks the flags, runs the removal, reports to <paramref name="output"/>.</summary>
  public static async Task<bool> RunAsync(IServiceProvider services, RedactPlayerInput input, TextWriter output)
  {
    if (input.GameFlag <= 0 || string.IsNullOrWhiteSpace(input.NameFlag))
    {
      await output.WriteLineAsync("Give both --game <code> and --name <name>.");
      return false;
    }

    var result = await services.GetRequiredService<PlayerRedaction>()
      .RedactAsync(input.GameFlag, input.NameFlag, input.DryRunFlag, input.ForceFlag, output);
    return result is RedactionResult.Removed or RedactionResult.DryRun;
  }
}
