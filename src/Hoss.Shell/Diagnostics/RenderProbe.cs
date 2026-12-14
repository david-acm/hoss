using Foundation;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.Extensions.Logging;
using WebKit;

namespace Hoss.Shell.Diagnostics;

/// <summary>
/// A check for CI's simulator run (<c>ios-shell.yml</c>, job "iOS app renders"), off unless the environment sets
/// <c>HOSS_RENDER_PROBE=1</c> (<c>SIMCTL_CHILD_HOSS_RENDER_PROBE</c>), which nothing on a phone does. It reads the web
/// view's page from the native side, with no Web Inspector: every two seconds it logs what the page holds (whether
/// Blazor started, what #app contains, the theme, the error banner, the page's script errors) and logs
/// <see cref="Rendered"/> once the landing page is there. The job fails unless that line appears.
/// </summary>
internal static class RenderProbe
{
  /// <summary>The line the CI job waits for.</summary>
  public const string Rendered = "render-probe: landing page rendered";

  private static readonly TimeSpan Every = TimeSpan.FromSeconds(2);
  private static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(3);

  public static bool Enabled => Environment.GetEnvironmentVariable("HOSS_RENDER_PROBE") == "1";

  // Before any of the page's own scripts: keeps the page's errors (script errors, failed loads, rejected promises,
  // console.error and console.warn) where the probe can read them.
  private const string Collector = """
    (function () {
      var errors = window.__hossProbeErrors = [];
      function keep(text) { if (errors.length < 50) errors.push(String(text).slice(0, 1000)); }
      window.addEventListener('error', function (e) {
        var t = e.target;
        if (t && t !== window && (t.src || t.href)) keep('load failed: ' + (t.src || t.href));
        else keep('error: ' + e.message + ' at ' + e.filename + ':' + e.lineno);
      }, true);
      window.addEventListener('unhandledrejection', function (e) {
        keep('unhandled rejection: ' + (e.reason && (e.reason.stack || e.reason)));
      });
      ['error', 'warn'].forEach(function (level) {
        var original = console[level];
        console[level] = function () {
          keep('console.' + level + ': ' + Array.prototype.map.call(arguments, String).join(' '));
          return original.apply(console, arguments);
        };
      });
    })();
    """;

  private const string Snapshot = """
    (function () {
      var app = document.getElementById('app');
      var errorUi = document.getElementById('blazor-error-ui');
      return JSON.stringify({
        url: location.href,
        readyState: document.readyState,
        blazor: typeof window.Blazor,
        appChildren: app ? app.childElementCount : -1,
        appHtmlLength: app ? app.innerHTML.length : -1,
        theme: !!document.getElementById('hoss-theme'),
        landing: !!document.querySelector('[data-testid="play-friends"]'),
        errorUi: errorUi ? getComputedStyle(errorUi).display : 'missing',
        bodyBackground: getComputedStyle(document.body).backgroundColor,
        styleSheets: document.styleSheets.length,
        scripts: Array.prototype.map.call(document.scripts, function (s) { return s.src; }),
        errors: window.__hossProbeErrors || 'no collector'
      });
    })()
    """;

  /// <summary>Adds the error collector to the web view's configuration, before the page loads.</summary>
  public static void Prepare(BlazorWebViewInitializingEventArgs e) =>
    e.Configuration.UserContentController.AddUserScript(
      new WKUserScript(new NSString(Collector), WKUserScriptInjectionTime.AtDocumentStart, isForMainFrameOnly: true));

  /// <summary>Starts reading the page every two seconds until the landing page is there, or for three minutes.</summary>
  public static void Start(WKWebView webView, IDispatcher dispatcher)
  {
    var started = DateTimeOffset.UtcNow;
    var done = false;
    var busy = false;
    dispatcher.StartTimer(Every, () =>
    {
      if (done || DateTimeOffset.UtcNow - started > GiveUpAfter)
        return false;
      if (!busy)
      {
        busy = true;
        _ = ReadAsync(webView, DateTimeOffset.UtcNow - started).ContinueWith(t =>
        {
          busy = false;
          if (t.Result)
            done = true;
        }, TaskScheduler.Default);
      }
      return true;
    });
  }

  private static async Task<bool> ReadAsync(WKWebView webView, TimeSpan elapsed)
  {
    try
    {
      var result = await webView.EvaluateJavaScriptAsync(new NSString(Snapshot));
      var json = result?.ToString() ?? "null";
      DeviceLog.Write(LogLevel.Information, $"render-probe at {elapsed.TotalSeconds:0}s: {json}");
      if (json.Contains("\"landing\":true", StringComparison.Ordinal))
      {
        DeviceLog.Write(LogLevel.Information, Rendered);
        return true;
      }
    }
    catch (Exception ex)
    {
      DeviceLog.Write(LogLevel.Warning, $"render-probe at {elapsed.TotalSeconds:0}s failed: {ex.Message}");
    }
    return false;
  }
}
