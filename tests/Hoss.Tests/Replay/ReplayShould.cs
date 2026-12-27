using System.Text.Json.Nodes;
using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.GetGame;
using Hoss.Features.ReturnToSeat;
using Hoss.Keys;
using Wolverine.Util;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Replay;

/// <summary>
/// Games stored by earlier versions, read by today's code: the same events must reach the same state, and a game saved
/// halfway must play on. A failure here means a real stored game would be lost or changed. Never edit a sample to make it
/// pass; keep the old shape readable (a V2 event, a fold of both) instead.
/// </summary>
public class ReplayShould
{
  private static readonly HossStore Store = HossStore.Instance;

  [Theory, MemberData(nameof(Samples.Everything), MemberType = typeof(Samples))]
  public void Find_the_class_of_every_stored_event(string sample)
  {
    foreach (var (alias, dotNetType) in Samples.Load(sample).DotNetTypes)
      Store.TypeOf(dotNetType).Should().NotBeNull(
        $"stored {alias} events are looked up by the name \"{dotNetType}\": when the class is renamed or moved the store leaves them out of the game without an error");
  }

  [Theory, MemberData(nameof(Samples.Everything), MemberType = typeof(Samples))]
  public void Read_every_field_of_every_stored_event(string sample)
  {
    // Written back, an event holds all it was stored with: a renamed field would come back empty or at its default.
    var stored = Samples.Load(sample);
    var lost = stored.Events.SelectMany((e, i) =>
      Differences.Between(JsonNode.Parse(e.Data), Store.WriteObject(Read(stored, e)), Samples.EventFieldsKept(sample), e.Alias).Select(d => $"event {i + 1}: {d}"));

    lost.Should().BeEmpty();
  }

  [Theory, MemberData(nameof(Samples.Games), MemberType = typeof(Samples))]
  public void Reach_the_recorded_state_after_every_event(string sample)
  {
    var stored = Samples.Load(sample);
    HossGame? game = null;
    var different = new List<string>();
    foreach (var e in stored.Events)
    {
      game = Fold(game, stored, e);
      different.AddRange(Changed(sample, stored, e, game));
    }

    different.Should().BeEmpty("the same events reach the same state on newer code");
  }

  [Theory, MemberData(nameof(Samples.Games), MemberType = typeof(Samples))]
  public void Carry_a_saved_game_on_from_every_move(string sample)
  {
    // What a deploy does to a game in play: load the snapshot the old version saved, then fold the next move onto it.
    var stored = Samples.Load(sample);
    var different = new List<string>();
    StoredEvent? saved = null;
    foreach (var save in stored.Saves)
    {
      var game = saved is null ? null : Store.Read<HossGame>(saved.State.ToJsonString());
      if (game is not null)
      {
        different.AddRange(Differences.Between(saved!.State, Store.WriteObject(game), Samples.FieldsKept(sample)).Select(d => $"loaded at version {game.Version}: {d}"));
        foreach (var player in game.Players)
          GameView.For(game, player.Id).Players.Should().HaveCount(game.Players.Count, "every player can still open the game");
      }

      foreach (var e in save)
      {
        game = Fold(game, stored, e);
        different.AddRange(Changed(sample, stored, e, game));
      }

      saved = save[^1];
    }

    different.Should().BeEmpty("a game saved by the old version goes on as it would have");
  }

  [Theory, MemberData(nameof(Samples.Games), MemberType = typeof(Samples))]
  public void Play_an_unfinished_game_on_with_todays_rules(string sample)
  {
    // Once from each kind of moment the game was saved in, from the saved snapshot and from its events.
    var stored = Samples.Load(sample);
    HossGame? game = null;
    var moments = new Dictionary<object, (HossGame Saved, HossGame Folded)>();
    foreach (var save in stored.Saves)
    {
      foreach (var e in save)
        game = Fold(game, stored, e);
      if (Seating.InPlay(game!) && !KnownDifferences.NeedsTheSeparateDiscard(sample, game!))
        moments.TryAdd((game!.Stage, game.AnsweringAHoss, game.PartnerAsk is null, game.LoneSeat is null, game.Players.Any(p => p.Waiting)),
          (Store.Read<HossGame>(save[^1].State.ToJsonString()), game));
    }

    foreach (var (moment, (saved, folded)) in moments)
      foreach (var start in new[] { saved, folded })
        PlayOn(start).Should().Match<HossGame>(g => g.Stage == GameStage.Finished || g.History.Count == start.History.Count + 2,
          $"a game saved at {moment} plays its hand and the next one");

    if (stored.FinalState["stage"]!.GetValue<string>() is not ("Finished" or "Lobby"))
      moments.Should().NotBeEmpty();
  }

  [Theory, MemberData(nameof(Samples.Everything), MemberType = typeof(Samples))]
  public void Find_the_saved_document_in_its_table(string sample)
  {
    var today = Samples.IsFeedback(sample) ? Store.QueryFor<FeedbackNote>() : Store.QueryFor<HossGame>();

    HossStore.TableIn(today).Should().Be(HossStore.TableIn(Samples.Load(sample).Query), "the table is named after the class: a renamed one reads a new, empty table");
  }

  [Theory, MemberData(nameof(Samples.Feedback), MemberType = typeof(Samples))]
  public void Keep_old_feedback_readable(string sample)
  {
    var stored = Samples.Load(sample);
    var at = stored.FinalState["submittedAt"]!.GetValue<DateTimeOffset>();
    var rebuilt = Read(stored, stored.Events.Single()) switch
    {
      FeedbackEvents.V1.FeedbackSubmitted v1 => FeedbackNoteProjection.Create(HossStore.Wrap(v1, stored.Stream, at)),
      FeedbackEvents.V2.FeedbackSubmittedV2 v2 => FeedbackNoteProjection.Create(HossStore.Wrap(v2, stored.Stream, at)),
      var other => throw new InvalidOperationException($"No feedback note is built from {other.GetType().Name}."),
    };

    Differences.Between(stored.FinalState, Store.WriteObject(rebuilt), Samples.FieldsKept(sample)).Should().BeEmpty();
    Store.Read<FeedbackNote>(stored.FinalState.ToJsonString()).Should().Be(rebuilt, "the inbox's saved note reads as the one made from its event");
  }

  [Fact]
  public void Keep_the_names_of_what_else_waits_in_the_database()
  {
    // Not games, so in no sample: the keys that protect the players' pages, and the messages that wait through a restart.
    HossStore.TableIn(Store.QueryFor<ProtectionKey>()).Should().Be("[hoss].[pc_doc_protectionkey]");
    typeof(GameChanged).ToMessageTypeName().Should().Be("Hoss.Features.GameChanged");
    typeof(BotTurn).ToMessageTypeName().Should().Be("Hoss.Features.Bots.BotTurn");
  }

  private static object Read(StoredSample sample, StoredEvent e) => Store.Read(Store.TypeOf(sample.DotNetTypes[e.Alias])!, e.Data);

  /// <summary>One event folded as the store folds it, which also stamps the stream's version.</summary>
  private static HossGame Fold(HossGame? game, StoredSample sample, StoredEvent e) =>
    HossGame.Fold(game, [Read(sample, e)]) with { Version = (game?.Version ?? 0) + 1 };

  private static IEnumerable<string> Changed(string sample, StoredSample stored, StoredEvent after, HossGame game)
  {
    var midMove = game.Version < stored.Events.Count && stored.Events[(int)game.Version].Save == after.Save;
    return Differences.Between(after.State, Store.WriteObject(game), Samples.FieldsKept(sample))
      .Where(d => !KnownDifferences.Explain(sample, after, midMove, d[..d.IndexOf(':')]))
      .Select(d => $"after event {game.Version} ({after.Alias}) {d}");
  }

  /// <summary>Everyone plays the hand and the next one through the real deciders (as an Easy bot would); a player who left comes back.</summary>
  private static HossGame PlayOn(HossGame game)
  {
    var hands = game.History.Count + 2;
    var dice = new Random(7);
    var shuffler = new Shuffler(new Random(7));
    for (var moves = 0; moves < 200 && game.History.Count < hands && game.Stage != GameStage.Finished; moves++)
    {
      var events = NextMove(game);
      events.Should().NotBeEmpty().And.NotContain(e => e is IHossError, $"move {moves} is legal");
      game = HossGame.Fold(game, events);
    }

    return game;

    IReadOnlyList<object> NextMove(HossGame now)
    {
      if (now.Players.FirstOrDefault(p => p.Waiting) is { } away)
        return ReturnToSeatDecider.Decide(new ReturnToSeat(away.Id), now);
      var player = now.Players.Single(p => p.Seat == now.ToMove[0]);
      return BotMoves.Run(BotBrain.Decide(BotView.For(now, player.Seat)!, BotLevel.Easy, dice), player.Id, now, shuffler);
    }
  }
}
