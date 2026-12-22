using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// How <see cref="GameSession.OnPushAsync"/> answers a <c>GameChanged</c> push (#405, docs/decisions/0011-apply-the-push.md).
/// With <see cref="GameSession.ApplyPushes"/> off (the <c>PushPayload</c> flag's default) every push re-reads the game, as
/// before. On, a push's public view is shown with the seat's own cards kept when nothing private can have changed; a push no
/// newer than the table is skipped; anything else re-reads. The viewer is Ana (player 1, seat 0).
/// </summary>
public sealed class PushPayloadShould
{
  private const long Shown = 10;

  private readonly FakeApi _api = new();

  private static readonly string GamePath = $"/api/games/{Code}";

  private int Reads => _api.Requests.Count(r => r.Method == HttpMethod.Get && r.PathAndQuery.StartsWith(GamePath, StringComparison.Ordinal));

  /// <summary>Ben (seat 1) is to play, Ana holds five cards: nothing of Ana's changes until it comes round to her.</summary>
  private static GameResponse BensTurn() =>
    Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 1, leader: 3, plays: [(3, "QS")]) with { Version = Shown };

  /// <summary>The public view of <paramref name="game"/> one move later, as the server pushes it: no cards, no seat's results.</summary>
  private static GameResponse PushOf(GameResponse game, int current, long version = Shown + 1) =>
    game with { Hand = [], LegalPlays = [], LegalBids = [], Advice = null, CurrentSeat = current, Version = version };

  private async Task<GameSession> SessionAsync(GameResponse shown, bool applyPushes = true, int? playerId = 1)
  {
    _api.Game = shown;
    var session = new GameSession(new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") }) { ApplyPushes = applyPushes };
    await session.LoadAsync(Code, playerId);
    return session;
  }

  [Fact]
  public async Task Read_the_game_again_on_every_push_when_applying_pushes_is_off()
  {
    var session = await SessionAsync(BensTurn(), applyPushes: false);
    var reads = Reads;
    _api.Game = BensTurn() with { CurrentSeat = 2, Version = Shown + 1 };

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2))).Should().Be(PushHandling.Reread);

    Reads.Should().Be(reads + 1);
    session.Game!.Version.Should().Be(Shown + 1);
  }

  [Fact]
  public async Task Show_a_newer_push_on_another_seats_turn_without_reading_and_keep_the_seats_cards()
  {
    var session = await SessionAsync(BensTurn());
    var reads = Reads;

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2))).Should().Be(PushHandling.Applied);

    Reads.Should().Be(reads, "the push's view stands in for the read");
    session.Game!.Version.Should().Be(Shown + 1);
    session.Game.CurrentSeat.Should().Be(2);
    session.Game.Hand.Should().Equal(Cards("JH", "JD", "AH", "KS", "10S"), "Ana's own cards are kept: a push carries nobody's");
    session.Game.TraceParent.Should().BeNull();
  }

  [Fact]
  public async Task Leave_the_table_as_it_is_for_a_push_no_newer_than_it()
  {
    var session = await SessionAsync(BensTurn());
    var reads = Reads;

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2, version: Shown))).Should().Be(PushHandling.Skipped);

    Reads.Should().Be(reads);
    session.Game!.CurrentSeat.Should().Be(1, "an older or repeated push never moves the table back (#94)");
  }

  [Fact]
  public async Task Read_the_game_again_when_the_push_makes_it_the_seats_turn()
  {
    var session = await SessionAsync(BensTurn());
    var reads = Reads;

    (await session.OnPushAsync(PushOf(BensTurn(), current: 0))).Should().Be(PushHandling.Reread,
      "only Ana's own read carries her legal plays and the advice");

    Reads.Should().Be(reads + 1);
  }

  [Fact]
  public async Task Read_the_game_again_when_the_seats_card_count_changed()
  {
    var session = await SessionAsync(BensTurn());
    var push = PushOf(BensTurn(), current: 2);
    push = push with { Players = [.. push.Players.Select(p => p.Seat == 0 ? p with { Cards = 4 } : p)] };

    (await session.OnPushAsync(push)).Should().Be(PushHandling.Reread, "her hand changed, and only her read shows how");
  }

  [Fact]
  public async Task Read_the_game_again_after_a_new_deal()
  {
    var session = await SessionAsync(BensTurn());

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2) with { HandNumber = 10 })).Should().Be(PushHandling.Reread);
  }

  [Fact]
  public async Task Read_the_game_again_on_a_reconnects_catch_up()
  {
    var session = await SessionAsync(BensTurn());
    var reads = Reads;

    (await session.OnPushAsync(pushed: null)).Should().Be(PushHandling.Reread, "a catch-up carries no view");

    Reads.Should().Be(reads + 1);
  }

  [Fact]
  public async Task Read_the_game_again_for_a_viewer_without_a_seat()
  {
    var session = await SessionAsync(BensTurn() with { Hand = [] }, playerId: null);

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2))).Should().Be(PushHandling.Reread);
  }
}
