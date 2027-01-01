using Hoss.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Polecat;
using Polecat.Linq;
using Wolverine;

namespace Hoss.Features.Bots;

/// <summary>
/// The startup sweep (#92, docs/decisions/0003-bots.md): once the host has started, every game in play whose turn is a
/// bot's gets that bot's <see cref="BotTurn"/> sent again. A bot otherwise moves only after a <see cref="GameChanged"/>
/// reaches <see cref="BotDriverHandler"/>; a stop while the driver waited hands that message to the next node only after
/// Wolverine's recovery (up to about 45 s after a restart, about 75 s after a crash), and a host that stops forgets the games
/// whose dead-lettered messages it was still to send again (<see cref="LostGameMessages"/>, which does that on a host that
/// keeps running). Then nothing at the table changes, and the table would wait for good.
/// </summary>
/// <remarks>
/// It cannot move a bot twice: a <see cref="BotTurn"/> carries the stream version it was due at, and
/// <see cref="BotTurnHandler"/> plays it only if the stream is still at that version with the same seat due, appending
/// at that version under optimistic concurrency. A recovered message, a live driver on another instance or a second
/// sweep that sends the same turn finds the stream moved on (dropped) or loses the race (discarded). A lesson hold
/// (<see cref="LessonHolds"/>) lives in memory only, so a freshly started host holds nothing and the sweep has no hold to
/// wait for; a hold placed afterwards is respected by <see cref="BotDriverHandler"/>, which every later turn goes through.
/// One game the sweep cannot read (a snapshot that throws in <see cref="BotTurn.Due"/>) is logged as an error and
/// skipped (#313): it must not stop the sweep, since this service's exception stops the host and no table would resume.
/// </remarks>
public sealed partial class BotRecovery(IServiceProvider services, IHostApplicationLifetime lifetime, ILogger<BotRecovery> log) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    await StartedAsync(stoppingToken);   // Wolverine is listening, so the turns are handled at once
    var sent = await SendDueTurnsAsync(stoppingToken);
    log.LogInformation("Bot recovery sent {BotTurns} due bot turns", sent);
  }

  /// <summary>Sends the due <see cref="BotTurn"/> of every game in play. Returns how many.</summary>
  public async Task<int> SendDueTurnsAsync(CancellationToken ct)
  {
    await using var scope = services.CreateAsyncScope();
    await using var session = scope.ServiceProvider.GetRequiredService<IDocumentStore>().QuerySession();
    // Someone is to move only in a game in play (none in the lobby, none once won). Not by Stage: the snapshot stores
    // enums by name (their JsonConverter), and Polecat's LINQ compares them as integers.
    var inPlay = await session.Query<HossGame>()
      .Where(g => g.CurrentSeat != null)
      .ToListAsync(ct);

    var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
    var sent = 0;
    foreach (var message in inPlay.Select(DueOrSkipped))
    {
      if (message is null)
        continue;
      await bus.PublishAsync(message);
      if (message is BotTurn)
        sent++;
    }
    return sent;
  }

  /// <summary>
  /// The game's due bot turn; for a person's answer to a Hoss a <see cref="GameChanged"/>, so the driver waits out what is
  /// left of their time; null when nothing is due, or when the game cannot be read (logged, #313).
  /// </summary>
  private object? DueOrSkipped(HossGame game)
  {
    try
    {
      return BotTurn.Due(game) as object ?? (BotTurn.TimeUp(game) is null ? null : new GameChanged(game.GameId.Value));
    }
    catch (Exception e) when (e is NullReferenceException or ArgumentException or InvalidOperationException or KeyNotFoundException
                               or IndexOutOfRangeException)   // a snapshot whose shape the rules cannot read
    {
      Unreadable(log, game.Id, e);
      return null;
    }
  }

  [LoggerMessage(Level = LogLevel.Error, Message = "Bot recovery skipped {GameStream}: its snapshot could not be read")]
  private static partial void Unreadable(ILogger logger, string? gameStream, Exception exception);

  private Task StartedAsync(CancellationToken ct)
  {
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    lifetime.ApplicationStarted.Register(() => started.TrySetResult());
    return started.Task.WaitAsync(ct);
  }
}
