using Hoss.Load;

// The load-test runner (docs/load-testing.md). Exit 0: the run completed (there are no pass/fail targets yet: the first
// staging run is the baseline); 2: the target is production (TargetGuard); 1: bad arguments or the runner failed.
var (options, error) = LoadOptions.Parse(args);
if (options is null)
{
  Console.Error.WriteLine(error);
  Console.Error.WriteLine(LoadOptions.Usage);
  return 1;
}

if (TargetGuard.Refusal(options.Target.ToString()) is { } refusal)
{
  Console.Error.WriteLine(refusal);
  return TargetGuard.RefusedExitCode;
}

// What-if #405: the runner applies push payloads unless HOSS_PUSH_PAYLOAD=0 (the experiment branch only).
Hoss.Ui.GameSession.UsePushPayload = Environment.GetEnvironmentVariable("HOSS_PUSH_PAYLOAD") != "0";
Console.WriteLine($"push payload: {(Hoss.Ui.GameSession.UsePushPayload ? "applied when safe (#405)" : "always re-read")}");

try
{
  var summary = await LoadRun.RunAsync(options with { Target = WithTrailingSlash(options.Target) }, Console.Out);
  Console.WriteLine($"Done: {summary.Games} games, tables {string.Join(", ", summary.Tables.Select(t => $"{t.Key} {t.Value}"))}"
    + (summary.Parameters.StoppedBecause is { } why ? $"; stopped because {why}" : "") + $". Reports in {options.Out}.");
  return 0;
}
catch (Exception e)   // the top-level handler: any runner failure is reported and exits 1, never an unhandled crash
{
  Console.Error.WriteLine($"The load run failed: {e}");
  return 1;
}

static Uri WithTrailingSlash(Uri target) => target.AbsolutePath.EndsWith('/') ? target : new Uri(target + "/");
