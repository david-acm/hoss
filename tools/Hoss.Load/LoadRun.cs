using System.Collections.Concurrent;
using NBomber.Contracts;
using NBomber.Contracts.Stats;
using NBomber.CSharp;

namespace Hoss.Load;

/// <summary>
/// One run (docs/load-testing.md): the scenario's tables as one NBomber scenario (each NBomber copy is a table in play; a
/// table whose game ends makes way for a new one), every move as an NBomber step, NBomber's reports plus summary.json and
/// games.txt in <see cref="LoadOptions.Out"/>. S2 and S6 stop themselves once <see cref="BreakDetector"/> says they broke.
/// </summary>
public static class LoadRun
{
  public const string ScenarioName = "tables";

  /// <summary>How long a table whose setup failed waits before NBomber starts the next one in its place.</summary>
  public static readonly TimeSpan SetupBackoff = TimeSpan.FromSeconds(1);

  public static async Task<RunSummary> RunAsync(LoadOptions options, TextWriter log)
  {
    var clock = TimeProvider.System;
    Directory.CreateDirectory(options.Out);
    var measurements = new Measurements(clock);
    var outcomes = new ConcurrentDictionary<TableOutcome, long>();
    var plan = LoadPlan.For(options);
    using var stop = new CancellationTokenSource();
    string? stoppedBecause = null;
    long tablesStarted = 0;
    long playersSeated = 0;
    var games = 0;

    await using var gamesFile = new StreamWriter(Path.Combine(options.Out, "games.txt"), append: false) { AutoFlush = true };
    var gamesLock = new SemaphoreSlim(1, 1);
    void GameCreated(int gameId)
    {
      gamesLock.Wait();
      try
      {
        gamesFile.WriteLine(gameId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        games++;
      }
      finally
      {
        gamesLock.Release();
      }
    }

    string NextName() => $"load-{options.RunId}-{Interlocked.Increment(ref playersSeated)}";

    var scenario = Scenario.Create(ScenarioName, async context =>
      {
        var index = Interlocked.Increment(ref tablesStarted) - 1;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.ScenarioCancellationToken, stop.Token);
        var table = new VirtualTable(TableMix.IsBotTable(index, options.BotShare), options, NextName, GameCreated, measurements, clock,
          (name, run) => StepAsync(context, measurements, clock, name, run));
        var outcome = await table.RunAsync(linked.Token);
        outcomes.AddOrUpdate(outcome, 1, (_, n) => n + 1);
        if (stoppedBecause is { } reason)
        {
          context.Logger.Information("Stopping the test: {Reason}", reason);
          context.StopCurrentTest(reason);
        }
        else if (outcome == TableOutcome.SetupFailed)
          await Task.Delay(SetupBackoff, clock, context.ScenarioCancellationToken).ContinueWith(_ => { }, TaskScheduler.Default);   // no tight loop against a failing app
        return outcome is TableOutcome.Finished or TableOutcome.Stopped
          ? Response.Ok(statusCode: outcome.ToString())
          : Response.Fail(statusCode: outcome.ToString(), message: $"table {table.GameId} {outcome}");
      })
      .WithoutWarmUp()
      .WithMaxFailCount(int.MaxValue)
      .WithRestartIterationOnFail(false)   // a failed move is the table's to handle (VirtualTable), not a reason to drop it
      .WithLoadSimulations([.. plan.Select(stage => Simulation.KeepConstant(stage.Tables, stage.During))]);

    using var watching = new CancellationTokenSource();
    var watcher = LoadPlan.StopsOnBreak(options.Scenario)
      ? WatchForBreakAsync(options.Scenario, measurements, clock, reason =>
        {
          stoppedBecause = reason;
          log.WriteLine($"Stopping: {reason}");
          stop.Cancel();
        }, watching.Token)
      : Task.CompletedTask;

    var started = clock.GetUtcNow();
    log.WriteLine($"Load run {options.RunId}: {options.Scenario} against {options.Target}, plan {string.Join(", ", plan.Select(s => $"{s.Tables} tables for {s.During}"))}");
    NBomberRunner.RegisterScenarios(scenario)
      .WithTestSuite("hoss")
      .WithTestName($"{options.Scenario}-{options.RunId}")
      .WithReportFolder(options.Out)
      .WithReportFormats(ReportFormat.Html, ReportFormat.Md, ReportFormat.Csv, ReportFormat.Txt)
      .WithScenarioCompletionTimeout(TimeSpan.FromSeconds(60))
      .Run();
    await watching.CancelAsync();
    await watcher;

    var summary = RunSummary.From(
      new RunParameters(options.Target.ToString(), options.Scenario.ToString(), options.RunId, options.Tables, options.Duration.ToString(),
        options.RampPerMinute, options.BotShare, options.Think, plan, started, clock.GetUtcNow(), stoppedBecause),
      measurements, outcomes, games);
    await File.WriteAllTextAsync(Path.Combine(options.Out, "summary.json"), summary.ToJson());
    return summary;
  }

  private static async Task<bool> StepAsync(IScenarioContext context, Measurements measurements, TimeProvider clock, string name, Func<Task<bool>> run)
  {
    var response = await Step.Run(name, context, async () =>
      await Timed.StepAsync(measurements, clock, name, run) ? Response.Ok() : Response.Fail(message: $"{name} failed"));
    return !response.IsError;
  }

  /// <summary>Every 10 s, checks the last minute against <see cref="BreakDetector"/>; calls <paramref name="broke"/> once.</summary>
  private static async Task WatchForBreakAsync(LoadScenario scenario, Measurements measurements, TimeProvider clock, Action<string> broke, CancellationToken ct)
  {
    try
    {
      while (true)
      {
        await Task.Delay(TimeSpan.FromSeconds(10), clock, ct);
        var since = measurements.Now - BreakDetector.Window;
        var stalled = measurements.Since(Measurements.Step + "table-stalled", since).Count;
        if (BreakDetector.Broken(scenario, measurements.Since(Measurements.Route, since), measurements.Since(Measurements.BotGap, since), stalled) is { } reason)
        {
          broke(reason);
          return;
        }
      }
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      // the run is over
    }
  }
}
