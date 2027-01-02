using Hoss.Features.GetGame;
using Hoss.Features.Lessons;
using Hoss.Features.QuickReactions;
using Hoss.Features.SummaryReady;
using Hoss.Ui;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hoss.UiTests.Harness;

/// <summary>The hub client without a socket: records connections and lets a test push <c>GameChanged</c>.</summary>
public sealed class FakeHub() : GameHubClient(null!, NullLogger<GameHubClient>.Instance)
{
  public List<int> Connections { get; } = [];

  public bool Disconnected { get; private set; }

  /// <summary>
  /// Runs while the socket is still joining the game's group: a change made here is one the hub never
  /// pushes to this page (it wasn't listening yet).
  /// </summary>
  public Action? WhileJoining { get; set; }

  public override Task ConnectAsync(int gameId, CancellationToken ct = default)
  {
    Connections.Add(gameId);
    WhileJoining?.Invoke();
    return Task.CompletedTask;
  }

  public override Task DisconnectAsync()
  {
    Disconnected = true;
    return Task.CompletedTask;
  }

  /// <summary>How often the page had its live connection started afresh.</summary>
  public int Renewals { get; private set; }

  public override Task RenewAsync()
  {
    Renewals++;
    return Task.CompletedTask;
  }

  public Task PushGameChangedAsync() => RaiseGameChangedAsync();

  /// <summary>A push that carries the move's W3C <c>traceparent</c> (or none).</summary>
  public Task PushGameChangedAsync(string? traceParent) => RaiseGameChangedAsync(traceParent);

  /// <summary>A push that carries its public view, as the server's does (#405), and the move's trace if it has one.</summary>
  public Task PushGameChangedAsync(GameResponse pushed) => RaiseGameChangedAsync(pushed, pushed.TraceParent);

  /// <summary>The reactions the page said: (game, player, token, reaction).</summary>
  public List<(int GameId, int PlayerId, string? Token, string Reaction)> Reactions { get; } = [];

  /// <summary>What the hub answers a reaction (Sent unless a test says otherwise; null: no connection).</summary>
  public ReactOutcome? Outcome { get; set; } = ReactOutcome.Sent;

  public override Task<ReactOutcome?> ReactAsync(int gameId, int playerId, string? seatToken, string reaction, CancellationToken ct = default)
  {
    Reactions.Add((gameId, playerId, seatToken, reaction));
    return Task.FromResult(Outcome);
  }

  /// <summary>The lesson holds the page asked for, in order: (game, player, token, hold or release).</summary>
  public List<(int GameId, int PlayerId, string? Token, bool Hold)> Holds { get; } = [];

  public override Task<LessonHoldOutcome?> HoldForLessonAsync(int gameId, int playerId, string? seatToken, bool hold, CancellationToken ct = default)
  {
    lock (Holds)
      Holds.Add((gameId, playerId, seatToken, hold));
    return Task.FromResult<LessonHoldOutcome?>(hold ? LessonHoldOutcome.Held : LessonHoldOutcome.Released);
  }

  /// <summary>What the page said of itself: (game, player, token, on screen or not).</summary>
  public List<(int GameId, int PlayerId, string? Token, bool Shown)> PagesShown { get; } = [];

  public override Task ShowPageAsync(int gameId, int playerId, string? seatToken, bool shown, CancellationToken ct = default)
  {
    PagesShown.Add((gameId, playerId, seatToken, shown));
    return Task.CompletedTask;
  }

  /// <summary>The hub relays a reaction to this page.</summary>
  public Task PushReactedAsync(ReactionSent sent) => RaiseReactedAsync(sent);

  /// <summary>The hand-summary dismisses the page sent: (game, player, token, handNumber).</summary>
  public List<(int GameId, int PlayerId, string? Token, int HandNumber)> SummaryDismisses { get; } = [];

  public override Task<SummaryDismissOutcome?> DismissHandSummaryAsync(int gameId, int playerId, string? seatToken, int handNumber, CancellationToken ct = default)
  {
    SummaryDismisses.Add((gameId, playerId, seatToken, handNumber));
    return Task.FromResult<SummaryDismissOutcome?>(SummaryDismissOutcome.Recorded);
  }

  /// <summary>The hub notifies the table that all waiting humans dismissed the hand summary.</summary>
  public Task PushHandSummaryReadyAsync(SummaryReadyNotice notice) => RaiseHandSummaryReadyAsync(notice);
}
