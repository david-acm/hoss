using Hoss.Domain;
using Hoss.Features.GetGame;
using JasperFx.Events;
using Polecat;

namespace Hoss.DataRequests;

/// <summary>What a removal did.</summary>
public enum RedactionResult { Removed, DryRun, GameNotFound, PlayerNotFound, StillInPlay, CheckFailed }

/// <summary>
/// Removes a person's name from a game on request (docs/data-requests.md), run by the <c>redact-player</c> command, never
/// over HTTP. The name lives in one stored event per game, the person's join (<see cref="HossEvents.V1.PlayerJoined"/> or
/// <see cref="HossEvents.V2.PlayerJoinedV2"/>), and a rematch copies it, so every game of the rematch chain is masked:
/// back along the stored <c>RematchStarted</c> links (<see cref="RematchChain"/>) and forward along
/// <see cref="HossGame.RematchGameId"/>. The joins are rewritten in one masking pass (Polecat's
/// <c>ApplyEventDataMasking</c>, archived events included: one commit, all or nothing), then each game's snapshot is
/// rebuilt from its events and checked. The name shows as the seat ("Player 3"). The report names game codes and seats
/// only, never a name, not even the one removed, and nothing is logged.
/// </summary>
public sealed class PlayerRedaction(IDocumentStore store, TimeProvider clock)
{
  private sealed record Target(HossGame Game, SeatedPlayer Person, StreamState State);

  public async Task<RedactionResult> RedactAsync(int gameId, string name, bool dryRun, bool force, TextWriter output, CancellationToken ct = default)
  {
    await using var session = store.QuerySession();
    if (await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), ct) is not { } game)
    {
      await output.WriteLineAsync($"Game {gameId}: not found. Nothing changed.");
      return RedactionResult.GameNotFound;
    }

    if (Redaction.PersonNamed(game, name) is null)
    {
      await output.WriteLineAsync($"Game {gameId}: no person by that name. Nothing changed.");
      return RedactionResult.PlayerNotFound;
    }

    var targets = new List<Target>();
    foreach (var (chained, person) in (await ChainAsync(session, game, ct))
               .Select(g => (Game: g, Person: Redaction.PersonNamed(g, name)))
               .Where(c => c.Person is not null))
      if (await session.Events.FetchStreamStateAsync(chained.Id, ct) is { } state)
        targets.Add(new Target(chained, person!, state));

    var others = targets.SelectMany(t => t.Game.Players.Where(p => p.Id != t.Person.Id).Select(p => p.DisplayName)).ToArray();
    var placeholder = Redaction.Placeholder(targets.First(t => t.Game.GameId.Value == gameId).Person.Seat, others);
    foreach (var target in targets)
      await output.WriteLineAsync(
        $"Game {target.Game.GameId.Value}: seat {target.Person.Seat.Number} ({target.Game.Stage}) {(dryRun ? "would show" : "will show")} as \"{placeholder}\".");

    var now = clock.GetUtcNow();
    var busy = targets.Where(t => Redaction.StillInPlay(t.Game, t.State.LastTimestamp, now)).ToArray();
    if (busy.Length > 0 && !force)
    {
      foreach (var target in busy)
        await output.WriteLineAsync($"Game {target.Game.GameId.Value}: still in play (changed within {Redaction.Settled.TotalMinutes:0} minutes).");
      await output.WriteLineAsync("Nothing changed. Try again later, or pass --force.");
      return RedactionResult.StillInPlay;
    }

    if (dryRun)
    {
      await output.WriteLineAsync("Dry run: nothing changed.");
      return RedactionResult.DryRun;
    }

    using (Redaction.Masking(placeholder))
      await store.Advanced.ApplyEventDataMasking(masking =>
      {
        foreach (var target in targets)
        {
          var person = target.Person.Id;
          masking.IncludeStream(target.Game.Id, e => Redaction.IsJoinOf(e.Data, person));
        }
      }, ct);

    var allGood = true;
    foreach (var target in targets)
      allGood &= await RebuildAndCheckAsync(target, placeholder, output, ct);

    await output.WriteLineAsync(allGood ? "Done." : "Check failed: see the lines above.");
    return allGood ? RedactionResult.Removed : RedactionResult.CheckFailed;
  }

  /// <summary>The game, the finished games before it and its rematches after it, oldest first.</summary>
  private static async Task<IReadOnlyList<HossGame>> ChainAsync(IQuerySession session, HossGame game, CancellationToken ct)
  {
    var chain = new List<HossGame>(await RematchChain.EarlierAsync(session, game, ct)) { game };
    var next = game.RematchGameId;
    while (next is { } id && chain.Count < RematchChain.MaxGames
      && await session.LoadAsync<HossGame>(GameId.StreamKeyFor(id.Value), ct) is { } later)
    {
      chain.Add(later);
      next = later.RematchGameId;
    }

    return chain;
  }

  /// <summary>
  /// Rebuilds the snapshot from the masked events and checks it against their fold. An archived stream is not rebuilt
  /// (Polecat folds only live events, which would delete its snapshot): its snapshot gets the placeholder in place.
  /// </summary>
  private async Task<bool> RebuildAndCheckAsync(Target target, string placeholder, TextWriter output, CancellationToken ct)
  {
    var key = target.Game.Id;
    if (target.State.IsArchived)
    {
      await using var write = store.LightweightSession();
      if (await write.LoadAsync<HossGame>(key, ct) is { } stored)
      {
        write.Store(stored with { Players = [.. stored.Players.Select(p => p.Id == target.Person.Id ? p with { Name = placeholder } : p)] });
        await write.SaveChangesAsync(ct);
      }
    }
    else
      await store.Advanced.RebuildSingleStreamAsync<HossGame>(key, ct);

    await using var session = store.QuerySession();
    var snapshot = await session.LoadAsync<HossGame>(key, ct);
    var events = target.State.IsArchived ? [] : await session.Events.FetchStreamAsync(key, token: ct);
    var fold = events.Count > 0 ? HossGame.Fold(null, events.Select(e => e.Data)) : snapshot;
    var good = snapshot is not null
      && snapshot.Player(target.Person.Id)?.Name == placeholder
      && fold!.Player(target.Person.Id)?.Name == placeholder
      && snapshot.Players.SequenceEqual(fold.Players);
    await output.WriteLineAsync(good
      ? $"Game {target.Game.GameId.Value}: seat {target.Person.Seat.Number} now shows as \"{placeholder}\"."
      : $"Game {target.Game.GameId.Value}: CHECK FAILED, the snapshot does not show the placeholder on seat {target.Person.Seat.Number}.");
    return good;
  }
}
