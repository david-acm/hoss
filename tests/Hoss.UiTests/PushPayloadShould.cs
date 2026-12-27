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
/// newer than the table is skipped; anything else re-reads. The viewer is Ana (player 1, seat 0). Every case of when
/// nothing private can have changed is <see cref="PushedViewShould"/>'s.
/// </summary>
public sealed class PushPayloadShould : IDisposable
{
  private const long Shown = 10;

  private readonly FakeApi _api = new();

  private readonly List<HttpClient> _clients = [];

  public void Dispose()
  {
    foreach (var client in _clients)
      client.Dispose();
    _api.Dispose();
  }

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
    var http = new HttpClient(_api, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") };
    _clients.Add(http);
    var session = new GameSession(new VisitClient(http)) { ApplyPushes = applyPushes };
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
  public async Task Read_the_game_again_when_the_push_asks_the_seat_beside_another()
  {
    var session = await SessionAsync(BensTurn());

    // The other three are asked about a Hoss at once; a push names the first of them as current, whoever reads it.
    (await session.OnPushAsync(PushOf(BensTurn(), current: 2) with { AskedSeats = [2, 0] })).Should().Be(PushHandling.Reread);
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

  // A read that failed shows its error until a read gets through (#96, #97): a push applied over it must not leave it up.

  [Fact]
  public async Task Read_the_game_again_and_clear_the_error_when_a_push_follows_a_failed_read()
  {
    var session = await SessionAsync(BensTurn());
    _api.Reply(HttpMethod.Get, GamePath, System.Net.HttpStatusCode.ServiceUnavailable);
    await session.RefreshAsync();
    session.Error.Should().NotBeNull("the read failed");
    _api.Reply(HttpMethod.Get, GamePath, Served.Results(BensTurn() with { CurrentSeat = 2, Version = Shown + 1 }));

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2))).Should().Be(PushHandling.Reread);

    session.Error.Should().BeNull("the table was read again, so the failed read's error is gone");
    session.Game!.Version.Should().Be(Shown + 1);
  }

  [Fact]
  public async Task Read_the_game_again_and_clear_cant_reach_the_table_when_a_push_comes()
  {
    var session = await SessionAsync(BensTurn());
    _api.Unreachable(HttpMethod.Get, GamePath);
    await session.RefreshAsync();
    session.Error.Should().Be(GameSession.Unreachable);
    _api.Reply(HttpMethod.Get, GamePath, Served.Results(BensTurn() with { CurrentSeat = 2, Version = Shown + 1 }));

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2))).Should().Be(PushHandling.Reread);

    session.Error.Should().BeNull();
  }

  [Fact]
  public async Task Read_the_game_again_rather_than_skip_a_push_while_a_read_error_shows()
  {
    var session = await SessionAsync(BensTurn());
    _api.Unreachable(HttpMethod.Get, GamePath);
    await session.RefreshAsync();
    _api.Reply(HttpMethod.Get, GamePath, Served.Results(BensTurn()));

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2, version: Shown))).Should().Be(PushHandling.Reread);

    session.Error.Should().BeNull();
  }

  [Fact]
  public async Task Keep_a_commands_error_when_a_push_is_applied()
  {
    var session = await SessionAsync(BensTurn());
    _api.Reject(HttpMethod.Post, $"/api/games/{Code}/players/1/cards", "NotYourTurn");
    await session.PlayCardAsync(Card.Parse("KS"));
    var error = session.Error;
    error.Should().NotBeNull();

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2))).Should().Be(PushHandling.Applied);

    session.Error.Should().Be(error, "a read never clears a command's error either");
  }

  // A lone hand (Hoss): the partner's card goes into the lone player's hand for one of theirs, so the count stays the
  // same while the cards change. Until the first trick is won, the two of them read their own view.

  /// <summary>Ana went Hoss and holds six again after the swap; Cy sits out; Ben is to play the first trick.</summary>
  private static GameResponse AnaAlone() => BensTurn() with
  {
    Hand = Cards("JH", "JD", "AH", "KS", "10S", "AS"),
    Players = [.. Four.Select(p => p with { Cards = p.Seat == 2 ? 5 : 6 })],
    LoneSeat = 0,
    SittingOut = 2,
    WinningBid = new BidView(1, 0, Bid.Hoss),
    CurrentTrick = new TrickView(0, [new PlayView(0, Card.Parse("AS"))], WonBy: null),
    LastTrick = null,
    TricksTaken = new TricksView(0, 0),
  };

  [Fact]
  public async Task Read_the_game_again_for_the_lone_player_until_the_first_trick_is_won()
  {
    var session = await SessionAsync(AnaAlone());

    (await session.OnPushAsync(PushOf(AnaAlone(), current: 3))).Should().Be(PushHandling.Reread,
      "a missed push with the partner's card would leave the hand she had before the swap");
  }

  [Fact]
  public async Task Read_the_game_again_for_the_lone_players_partner_until_the_first_trick_is_won()
  {
    var cys = AnaAlone() with { Hand = Cards("AC", "KC", "JC", "10C", "9C") };
    var session = await SessionAsync(cys, playerId: 3);

    (await session.OnPushAsync(PushOf(cys, current: 3))).Should().Be(PushHandling.Reread);
  }

  [Fact]
  public async Task Show_the_push_for_the_lone_player_once_a_trick_is_won()
  {
    var later = AnaAlone() with { TricksTaken = new TricksView(1, 0), LastTrick = BensTurn().LastTrick };
    var session = await SessionAsync(later);

    (await session.OnPushAsync(PushOf(later, current: 3))).Should().Be(PushHandling.Applied);
  }

  [Fact]
  public async Task Read_the_game_again_on_a_lobby_push()
  {
    var lobby = new GameResponse(Code, [Four[0] with { Ready = false, Cards = 0 }, Four[1] with { Ready = false, Cards = 0 }], false, [])
    {
      Stage = GameStage.Lobby,
      Version = Shown,
      Series = new SeriesView(2, NorthSouth: 1, EastWest: 0),
    };
    var session = await SessionAsync(lobby);
    var push = lobby with { Version = Shown + 1, Series = null, Players = [.. lobby.Players.Select(p => p with { Ready = true })] };

    (await session.OnPushAsync(push)).Should().Be(PushHandling.Reread, "a lobby push carries no series; the read does");

    session.Game!.Series.Should().Be(new SeriesView(2, NorthSouth: 1, EastWest: 0));
  }

  /// <summary>Between tricks: Dee (seat 3) is to lead, so nothing is ruled out for Ana yet.</summary>
  private static GameResponse DeesLead() =>
    Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 3, leader: 3, plays: []) with { Version = Shown };

  [Fact]
  public async Task Read_the_game_again_once_the_trick_is_led_to_learn_which_cards_will_follow()
  {
    var session = await SessionAsync(DeesLead());
    var reads = Reads;
    _api.Game = BensTurn() with { Version = Shown + 1 };

    (await session.OnPushAsync(PushOf(BensTurn(), current: 1) with { NextPlays = [] })).Should().Be(PushHandling.Reread,
      "only Ana's own read says which of her cards will follow");

    Reads.Should().Be(reads + 1);
    session.Game!.NextPlays.Should().BeEquivalentTo(Cards("KS", "10S"));
  }

  [Fact]
  public async Task Keep_the_cards_that_will_follow_while_the_same_trick_goes_on()
  {
    var session = await SessionAsync(BensTurn());

    (await session.OnPushAsync(PushOf(BensTurn(), current: 2) with { NextPlays = [] })).Should().Be(PushHandling.Applied);

    session.Game!.NextPlays.Should().BeEquivalentTo(Cards("KS", "10S"), "the suit led does not change within a trick");
  }

  [Fact]
  public async Task Forget_the_cards_that_would_follow_once_the_seat_has_played_or_the_trick_is_over()
  {
    // Ana led K♠ and Ben is to play: nothing is ruled out for her next card.
    var led = Playing(hand: ["JH", "JD", "AH", "10S"], current: 1, leader: 0, plays: [(0, "KS")]) with { Version = Shown };
    var session = await SessionAsync(led with { Players = [.. led.Players.Select(p => p.Seat == 0 ? p with { Cards = 4 } : p)] });
    var push = PushOf(session.Game!, current: 2) with { NextPlays = [] };

    (await session.OnPushAsync(push)).Should().Be(PushHandling.Applied);

    session.Game!.NextPlays.Should().BeEmpty();
  }
}
