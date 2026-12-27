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

// The virtual players answer pushes as the target's table page does, by its PushPayload flag (#405; GET /api/features,
// as the iOS app reads it). No answer: the flag's default, off.
options = options with { Target = WithTrailingSlash(options.Target) };
using (var features = new HttpClient { BaseAddress = options.Target, Timeout = TimeSpan.FromSeconds(30) })
{
  var flags = await new Hoss.Ui.ServerSettingsClient(new Hoss.Ui.VisitClient(features)).ReadFeaturesAsync();
  options = options with { ApplyPushes = flags?.GetValueOrDefault(Hoss.Features.GetFeatures.HossFeatures.PushPayload) == true };
}

Console.WriteLine($"Pushes: {(options.ApplyPushes ? "applied when safe (PushPayload on)" : "always re-read (PushPayload off)")}");

try
{
  var summary = await LoadRun.RunAsync(options, Console.Out);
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
