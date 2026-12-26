using System.Globalization;
using Hoss.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Hoss.Features.PlaceBid;

/// <summary>
/// The one setting for how long the others have to answer a Hoss (rule 5, docs/hoss-answer-time.md): whole seconds, read from the
/// configuration at every bid, so a change needs no restart. The Hoss keeps the time it was called with
/// (<see cref="HossEvents.V1.BidPlaced.AnswerSeconds"/>), and the table's bar, the server's wait and the bots' pace all come from there: a
/// change is for the next Hoss. Logs the time in force at the start, when it is not the default, and whenever it changes.
/// </summary>
public sealed partial class HossAnswerTime(IConfiguration configuration, ILogger<HossAnswerTime> log) : IHostedService, IDisposable
{
  public const string Key = "Hoss:HossAnswerSeconds";

  /// <summary>The most it can be. The wait holds a place in the bots' queue, whose messages may run for a minute.</summary>
  public const int Longest = 30;

  /// <summary>What the server waits on top of the time on screen, for the Hoss to reach a phone and the answer to come back.</summary>
  public static readonly TimeSpan Network = TimeSpan.FromMilliseconds(500);

  private IDisposable? _watching;
  private int _said = BidRules.HossAnswerSeconds;

  /// <summary>The seconds in force now; 0 is no limit.</summary>
  public int Seconds => From(configuration[Key]).Seconds;

  /// <summary>The setting as written. Never throws, so a typing mistake cannot stop the game: anything it can't be is the default, with what is wrong.</summary>
  public static (int Seconds, string? Problem) From(string? written)
  {
    if (string.IsNullOrWhiteSpace(written))
      return (BidRules.HossAnswerSeconds, null);
    if (int.TryParse(written, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 0 and <= Longest)
      return (seconds, null);
    return (BidRules.HossAnswerSeconds, $"{Key} is not a whole number from 0 to {Longest}, so it counts as {BidRules.HossAnswerSeconds}");
  }

  public Task StartAsync(CancellationToken cancellationToken)
  {
    _watching = ChangeToken.OnChange(configuration.GetReloadToken, Say);
    Say();
    return Task.CompletedTask;
  }

  public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

  public void Dispose() => _watching?.Dispose();

  private void Say()
  {
    var (seconds, problem) = From(configuration[Key]);
    // A mistake is said once too, even when the time stays what it was.
    var saying = problem is null ? seconds : -1;
    if (Interlocked.Exchange(ref _said, saying) == saying)
      return;
    if (problem is null)
      InForce(log, seconds);
    else
      Unclear(log, seconds, problem);
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Time to answer a Hoss in force: {AnswerSeconds} seconds (0 is no limit)")]
  private static partial void InForce(ILogger logger, int answerSeconds);

  [LoggerMessage(Level = LogLevel.Warning, Message = "Time to answer a Hoss in force: {AnswerSeconds} seconds; {Problem}")]
  private static partial void Unclear(ILogger logger, int answerSeconds, string problem);
}
