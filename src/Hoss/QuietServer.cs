using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Hoss;

/// <summary>
/// The one setting for how little a server nobody plays on asks of the network (docs/telemetry.md#a-quiet-server): on unless
/// <c>Hoss:QuietServer</c> is <c>false</c>, which brings back Wolverine's own timings and Live Metrics
/// (<c>Hoss.Web/Telemetry</c>). Wolverine takes its timings once, so a change counts from the server's next start. Logs at the
/// start which of the two it runs with.
/// </summary>
/// <remarks>
/// A Wolverine extension, and not part of <see cref="CritterStack"/>'s <c>AddWolverine</c>, because that runs before the App
/// Configuration store is in the configuration.
/// </remarks>
public sealed partial class QuietServer(IConfiguration configuration, ILogger<QuietServer> log) : IWolverineExtension
{
  public const string Key = "Hoss:QuietServer";

  /// <summary>
  /// How often Wolverine looks for stored messages that wait, lost ones included. Its default is 5 s; these looks were half
  /// of what a server nobody plays on got from its database. A lost message takes two of them (one releases it, the next
  /// hands it out), so a table waits for it up to 30 s (<c>InboxStaleTime</c>) and twice this long.
  /// </summary>
  public static readonly TimeSpan StoredMessagesPoll = TimeSpan.FromSeconds(10);

  /// <summary>How often Wolverine looks for messages that a stopped server still held. Its default is 5 s.</summary>
  public static readonly TimeSpan StoppedServersPoll = TimeSpan.FromSeconds(30);

  /// <summary>Whether the server is to be quiet, from the setting as written: anything but true or false counts as unset.</summary>
  public static bool IsOn(IConfiguration configuration) => !bool.TryParse(configuration[Key], out var on) || on;

  public void Configure(WolverineOptions options)
  {
    var on = IsOn(configuration);
    if (on)
    {
      // The first finds scheduled messages that are due (Hoss schedules none), lost ones and those no server holds; the
      // second releases what a stopped server still held. Neither is on the way of a message in normal play: that one is
      // queued in memory as its change commits.
      options.Durability.ScheduledJobPollingTime = StoredMessagesPoll;
      options.Durability.OrphanedMessageSweepPollingTime = StoppedServersPoll;
    }

    if (string.IsNullOrWhiteSpace(configuration[Key]) || bool.TryParse(configuration[Key], out _))
      InForce(log, on);
    else
      Unclear(log, on, Key);
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Quiet server: {QuietServer}")]
  private static partial void InForce(ILogger logger, bool quietServer);

  [LoggerMessage(Level = LogLevel.Warning, Message = "Quiet server: {QuietServer}; {Setting} is neither true nor false, so it counts as unset")]
  private static partial void Unclear(ILogger logger, bool quietServer, string setting);
}
