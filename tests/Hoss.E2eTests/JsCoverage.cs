using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// Chromium's JS coverage of Hoss.Ui's own scripts (<c>src/Hoss.Ui/wwwroot/hoss-*.js</c>), on when
/// <c>HOSS_JS_COVERAGE</c> names a folder (CI's E2E shards set it). Playwright for .NET has no <c>page.coverage</c>, so
/// this does what it does over CDP: every page a test opens through <see cref="HossAppFixture.Browser"/> starts V8's
/// precise block coverage before its first navigation, and when its context closes (or the run ends) the counts of our
/// scripts are written as one V8 coverage JSON per page. <c>tests/scripts/js-coverage.mjs</c> merges those files across
/// tests and shards into a Cobertura report (CI's Coverage gate job). Off, the browser is handed out untouched.
/// </summary>
public sealed partial class JsCoverage
{
  public const string DirectoryVariable = "HOSS_JS_COVERAGE";

  private readonly string _directory;
  private readonly ConcurrentDictionary<IPage, Lazy<Task<ICDPSession?>>> _pages = new();
  private int _written;

  private JsCoverage(string directory) => _directory = directory;

  /// <summary>The coverage the environment asks for, or null (off).</summary>
  public static JsCoverage? FromEnvironment()
  {
    var directory = Environment.GetEnvironmentVariable(DirectoryVariable);
    if (string.IsNullOrWhiteSpace(directory))
      return null;
    Directory.CreateDirectory(directory);
    return new JsCoverage(Path.GetFullPath(directory));
  }

  /// <summary>The browser the tests use: its contexts and pages record coverage.</summary>
  public IBrowser Wrap(IBrowser browser) => BrowserProxy.For(browser, this);

  /// <summary>Writes the coverage of every page still open (the end of the run: contexts a test never closed).</summary>
  public Task FlushAsync() => TakeAsync(_pages.Keys.ToList());

  /// <summary>How many coverage files this run wrote.</summary>
  public int Written => _written;

  internal Task<ICDPSession?> StartAsync(IBrowserContext context, IPage page) =>
    _pages.GetOrAdd(page, p => new Lazy<Task<ICDPSession?>>(() => StartCoverageAsync(context, p))).Value;

  private static async Task<ICDPSession?> StartCoverageAsync(IBrowserContext context, IPage page)
  {
    try
    {
      var cdp = await context.NewCDPSessionAsync(page);
      await cdp.SendAsync("Profiler.enable");
      await cdp.SendAsync("Profiler.startPreciseCoverage", new() { ["callCount"] = false, ["detailed"] = true });
      return cdp;
    }
    catch (PlaywrightException)
    {
      return null;   // the page closed at once: nothing to measure
    }
  }

  internal async Task TakeAsync(IEnumerable<IPage> pages)
  {
    // Claim each page once (a page closed already has nothing left to take).
    var claimed = pages
      .Select(page => (page, started: _pages.TryRemove(page, out var started) ? started : null))
      .Where(claim => claim.started is not null && !claim.page.IsClosed)
      .Select(claim => claim.started!)
      .ToList();
    foreach (var started in claimed)
    {
      var cdp = await started.Value;
      if (cdp is null)
        continue;
      try
      {
        var taken = await cdp.SendAsync("Profiler.takePreciseCoverage");
        if (taken?.TryGetProperty("result", out var scripts) == true)
          await WriteAsync(scripts);
      }
      catch (PlaywrightException)
      {
        // closed meanwhile (a test closed the page itself): its counts are gone
      }
    }
  }

  private async Task WriteAsync(JsonElement scripts)
  {
    var ours = scripts.EnumerateArray()
      .Where(script => OurScript().IsMatch(script.GetProperty("url").GetString() ?? ""))
      .ToList();
    if (ours.Count == 0)
      return;
    var file = Path.Combine(_directory, $"page-{Environment.ProcessId}-{Interlocked.Increment(ref _written)}.json");
    await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new { result = ours }));
  }

  /// <summary>Hoss.Ui's static scripts as the page loads them (/_content/Hoss.Ui/hoss-*.js).</summary>
  [GeneratedRegex(@"/_content/Hoss\.Ui/hoss-[\w-]+\.js(\?.*)?$")]
  private static partial Regex OurScript();

  /// <summary>Forwards every call to the real object; subclasses step in where coverage starts or is taken.</summary>
  public abstract class Forwarder<T> : DispatchProxy where T : class
  {
    protected T Target { get; private set; } = null!;
    protected JsCoverage Coverage { get; private set; } = null!;

    protected static T Create<TProxy>(T target, JsCoverage coverage) where TProxy : Forwarder<T>
    {
      var proxy = DispatchProxy.Create<T, TProxy>();
      var forwarder = (Forwarder<T>)(object)proxy;
      forwarder.Target = target;
      forwarder.Coverage = coverage;
      return proxy;
    }

    protected object? Forward(MethodInfo method, object?[]? args)
    {
      try
      {
        return method.Invoke(Target, args);
      }
      catch (TargetInvocationException e) when (e.InnerException is not null)
      {
        ExceptionDispatchInfo.Capture(e.InnerException).Throw();
        throw;
      }
    }
  }

  /// <summary>The browser: each new context records coverage, and so does a page opened straight on the browser.</summary>
  public class BrowserProxy : Forwarder<IBrowser>
  {
    internal static IBrowser For(IBrowser browser, JsCoverage coverage) => Create<BrowserProxy>(browser, coverage);

    protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
    {
      nameof(IBrowser.NewContextAsync) => NewContextAsync((Task<IBrowserContext>)Forward(method, args)!),
      nameof(IBrowser.NewPageAsync) => NewPageAsync((Task<IPage>)Forward(method, args)!),
      _ => Forward(method, args),
    };

    private async Task<IBrowserContext> NewContextAsync(Task<IBrowserContext> created) =>
      ContextProxy.For(await created, Coverage);

    private async Task<IPage> NewPageAsync(Task<IPage> created)
    {
      var page = await created;
      await Coverage.StartAsync(page.Context, page);
      return page;
    }
  }

  /// <summary>A context: its pages record coverage from before their first navigation; closing it writes their counts.</summary>
  public class ContextProxy : Forwarder<IBrowserContext>
  {
    internal static IBrowserContext For(IBrowserContext context, JsCoverage coverage)
    {
      var proxy = Create<ContextProxy>(context, coverage);
      context.Page += (_, page) => _ = coverage.StartAsync(context, page);   // a popup, or a page opened by a test
      return proxy;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
    {
      nameof(IBrowserContext.NewPageAsync) => NewPageAsync((Task<IPage>)Forward(method, args)!),
      nameof(IBrowserContext.CloseAsync) => CloseAsync(method, args),
      nameof(IAsyncDisposable.DisposeAsync) => new ValueTask(CloseAsync(method, args)),
      _ => Forward(method, args),
    };

    private async Task<IPage> NewPageAsync(Task<IPage> created)
    {
      var page = await created;
      await Coverage.StartAsync(Target, page);
      return page;
    }

    private async Task CloseAsync(MethodInfo method, object?[]? args)
    {
      await Coverage.TakeAsync(Target.Pages);
      var closing = Forward(method, args);
      if (closing is ValueTask valueTask)
        await valueTask;
      else
        await (Task)closing!;
    }
  }
}
