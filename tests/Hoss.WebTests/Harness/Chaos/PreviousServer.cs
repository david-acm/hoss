using System.Collections.Concurrent;
using System.Diagnostics;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The version of Hoss this change replaces, as a server of its own (its real <c>Program</c>, in its own process, in
/// Production like the deployed one) on the test's database: what still runs for some seconds after a deploy starts the new
/// version. <c>tests/scripts/previous-server.sh</c> builds it and prints where; <see cref="Variable"/> hands it to the tests.
/// </summary>
public sealed class PreviousServer : IAsyncDisposable
{
  /// <summary>The environment variable with the path of the previous version's <c>Hoss.Web.dll</c>.</summary>
  public const string Variable = "HOSS_PREVIOUS_SERVER";

  /// <summary>Its <c>Hoss.Web.dll</c>.</summary>
  public static string Dll => Path.GetFullPath(Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } dll ? dll
    : throw new InvalidOperationException($"{Variable} is not set: tests/scripts/previous-server.sh builds the previous version and prints what to set."));

  private static readonly TimeSpan StartPatience = TimeSpan.FromSeconds(90), StopPatience = TimeSpan.FromSeconds(45);

  private readonly Process _process;
  private readonly ConcurrentQueue<string> _output = new();
  private readonly TaskCompletionSource<Uri> _listening = new(TaskCreationOptions.RunContinuationsAsynchronously);

  private PreviousServer(Process process) => _process = process;

  /// <summary>Its API, once it listens.</summary>
  public HttpClient Http { get; private set; } = null!;

  /// <summary>The last it logged, for a failure's message.</summary>
  public string Log => string.Join('\n', _output.TakeLast(80));

  /// <summary>Starts it, and waits until it answers.</summary>
  /// <param name="connectionString">The database it shares with the new version.</param>
  /// <param name="dealDelay">How long its bots wait before they deal the next hand; they make every other move at once.</param>
  public static async Task<PreviousServer> StartAsync(string connectionString, TimeSpan dealDelay)
  {
    var start = new ProcessStartInfo("dotnet", [Dll])
    {
      WorkingDirectory = Path.GetDirectoryName(Dll)!, RedirectStandardOutput = true, RedirectStandardError = true,
    };
    foreach (var (name, value) in new Dictionary<string, string>
    {
      ["ASPNETCORE_ENVIRONMENT"] = "Production",
      ["ASPNETCORE_URLS"] = "http://127.0.0.1:0",
      ["ConnectionStrings__Hoss"] = connectionString,
      ["FeatureManagement__RateLimits"] = "false",   // every player of the test calls from one address
      ["Hoss__HossAnswerSeconds"] = "0",             // no limit, as on the test's own host
      ["Bots__MoveDelay"] = "00:00:00",
      ["Bots__FirstBidDelay"] = "00:00:00",
      ["Bots__RevealDelay"] = "00:00:00",
      ["Bots__DealDelay"] = dealDelay.ToString("c"),
    })
      start.Environment[name] = value;

    var server = new PreviousServer(new Process { StartInfo = start, EnableRaisingEvents = true });
    try
    {
      await server.ListenAsync();
      return server;
    }
    catch
    {
      await server.DisposeAsync();
      throw;
    }
  }

  private async Task ListenAsync()
  {
    const string listening = "Now listening on: ";
    _process.OutputDataReceived += (_, line) => Read(line.Data);
    _process.ErrorDataReceived += (_, line) => Read(line.Data);
    _process.Exited += (_, _) => _listening.TrySetException(new InvalidOperationException("it stopped before it listened"));
    _process.Start();
    _process.BeginOutputReadLine();
    _process.BeginErrorReadLine();
    try
    {
      Http = new HttpClient { BaseAddress = await _listening.Task.WaitAsync(StartPatience) };
    }
    catch (Exception e) when (e is InvalidOperationException or TimeoutException)
    {
      throw new InvalidOperationException($"The previous version did not start beside this one ({e.Message}). Its log:\n{Log}", e);
    }

    void Read(string? line)
    {
      if (line is null)
        return;
      _output.Enqueue(line);
      if (line.IndexOf(listening, StringComparison.Ordinal) is >= 0 and var at)
        _listening.TrySetResult(new Uri(line[(at + listening.Length)..].Trim()));
    }
  }

  /// <summary>Stops it as the platform does at the end of a deploy: SIGTERM, then time to hand over what it holds.</summary>
  public async Task StopAsync()
  {
    using var terminate = Process.Start("kill", ["-TERM", $"{_process.Id}"]);
    await terminate.WaitForExitAsync();
    await _process.WaitForExitAsync().WaitAsync(StopPatience);
  }

  public async ValueTask DisposeAsync()
  {
    Http?.Dispose();
    if (HasStarted() && !_process.HasExited)
      try
      {
        await StopAsync();   // not killed: a server that vanished leaves the database a node to eject, a minute later
      }
      catch (TimeoutException)
      {
        _process.Kill(entireProcessTree: true);
      }

    _process.Dispose();

    bool HasStarted()
    {
      try
      {
        return _process.Id > 0;
      }
      catch (InvalidOperationException)   // Start never ran, or failed
      {
        return false;
      }
    }
  }
}

/// <summary>A test beside the previous version's server; see <see cref="DeployOverlap.SkipReason"/>.</summary>
public sealed class DeployOverlapFactAttribute : FactAttribute
{
  public DeployOverlapFactAttribute() => Skip = DeployOverlap.SkipReason;
}

/// <inheritdoc cref="DeployOverlapFactAttribute"/>
public sealed class DeployOverlapTheoryAttribute : TheoryAttribute
{
  public DeployOverlapTheoryAttribute() => Skip = DeployOverlap.SkipReason;
}

public static class DeployOverlap
{
  /// <summary>
  /// Why the tests don't run, or null: there is no previous version to run (never so on a pull request, where a missing one
  /// fails them), or the owner accepted this branch's break (<c>Chaos/deploy-overlap-accepted.txt</c>).
  /// </summary>
  public static string? SkipReason
  {
    get
    {
      var branch = Environment.GetEnvironmentVariable("GITHUB_HEAD_REF");   // a pull request's, set by GitHub
      var accepted = File.ReadLines(Path.Join(AppContext.BaseDirectory, "Chaos", "deploy-overlap-accepted.txt"))
        .Where(line => !line.StartsWith('#')).Select(line => line.Split(' ', 2))
        .FirstOrDefault(line => line.Length == 2 && line[0] == branch);
      if (accepted is not null)
        return $"Accepted for {branch}: {accepted[1]}";

      return string.IsNullOrEmpty(branch) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable(PreviousServer.Variable))
        ? $"No previous version: set {PreviousServer.Variable} to what tests/scripts/previous-server.sh prints"
        : null;
    }
  }
}
