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
/// Wolverine's recovery (about 20 s after a restart, about 65 s after a crash), and a turn dead-lettered after its
/// retries is never handled again. Then nothing at the table changes, and the table would wait for good.
/// </summary>
/// <remarks>
/// It cannot move a bot twice: a <see cref="BotTurn"/> carries the stream version it was due at, and
/// <see cref="BotTurnHandler"/> plays it only if the stream is still at that version with the same seat due, appending
/// at that version under optimistic concurrency. A recovered message, a live driver on another instance or a second
/// sweep that sends the same turn finds the stream moved on (dropped) or loses the race (discarded). A lesson hold
/// (<see cref="LessonHolds"/>) lives in memory only, so a freshly started host holds nothing and the sweep has no hold to
/// wait for; a hold placed afterwards is respected by <see cref="BotDriverHandler"/>, which every later turn goes through.
/// </remarks>
public sealed class BotRecovery(IServiceProvider services, IHostApplicationLifetime lifetime, ILogger<BotRecovery> log) : BackgroundService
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
    var turns = inPlay.Select(BotTurn.Due).OfType<BotTurn>().ToList();
    foreach (var turn in turns)
      await bus.PublishAsync(turn);
    return turns.Count;
  }

  private Task StartedAsync(CancellationToken ct)
  {
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    lifetime.ApplicationStarted.Register(() => started.TrySetResult());
    return started.Task.WaitAsync(ct);
  }
}
