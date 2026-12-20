using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.Rematch;

public class RematchDeciderShould
{
  private static readonly GameId NextGame = new(777_777);

  /// <summary>Ann's Hoss took all six and North-South reached 31.</summary>
  private static readonly object[] Won =
    [.. AnnPlaysAloneSpades, new V1.HandScored(Team.NorthSouth, 12, new GameScore(31, 4)), new V1.GameWon(Team.NorthSouth)];

  private static IReadOnlyList<object> Rematch(HossGame state, PlayerId player, GameId? newGameId = null) =>
    Hoss.Features.Rematch.RematchDecider.Decide(new Hoss.Features.Rematch.Rematch(player, newGameId ?? NextGame), state);

  [Fact]
  public void Start_the_rematch_of_a_finished_game() =>
    Rematch(Given(Won), Bob).Should().Equal(new V1.RematchStarted(NextGame));

  [Fact]
  public void Record_the_rematch_on_the_finished_game()
  {
    var game = Given([.. Won, new V1.RematchStarted(NextGame)]);

    game.RematchGameId.Should().Be(NextGame);
    game.Stage.Should().Be(GameStage.Finished);
  }

  [Fact]
  public void Add_nothing_when_the_rematch_was_already_started() =>
    Rematch(Given([.. Won, new V1.RematchStarted(NextGame)]), Cid, newGameId: new GameId(123_456)).Should().BeEmpty();

  [Fact]
  public void Reject_a_rematch_before_the_game_is_over() =>
    Rematch(Given(PlayingSpades), Ann).Should().Equal(new WrongStage(GameStage.Finished, GameStage.Playing));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    Rematch(Given(Won), new PlayerId(9)).Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Open_the_new_game_with_the_same_four_players_in_the_same_seats() =>
    Hoss.Features.Rematch.RematchDecider.NewGame(Given(Won), NextGame).Should().Equal(
      new V1.GameCreated(NextGame),
      JoinedV2(1, "Ann", Team.NorthSouth, 0, seatTokenHash: null),
      JoinedV2(2, "Bob", Team.EastWest, 1, seatTokenHash: null),
      JoinedV2(3, "Cid", Team.NorthSouth, 2, seatTokenHash: null),
      JoinedV2(4, "Dee", Team.EastWest, 3, seatTokenHash: null));

  [Fact]
  public void Carry_a_stored_name_over_as_it_is_even_one_the_name_rules_would_now_turn_down()
  {
    // Names stored before the name rules are kept: a rematch copies them and never re-checks them.
    var longName = new string('x', 40);
    var won = Won.Select(e => e is V1.PlayerJoined { PlayerId.Value: 1 } ann ? ann with { Name = longName } : e).ToArray();

    Hoss.Features.Rematch.RematchDecider.NewGame(Given(won), NextGame)
      .Should().Contain(JoinedV2(1, longName, Team.NorthSouth, 0, seatTokenHash: null));
  }

  [Fact]
  public void Carry_each_persons_seat_token_hash_over_so_the_token_they_hold_opens_the_new_seat()
  {
    var withTokens = Given(
      Created,
      JoinedV2(1, "Ann", Team.NorthSouth, 0, "ANN"),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
      JoinedV2(3, "Cid", Team.NorthSouth, 2, "CID"),
      Joined(4, "Dee", Team.EastWest, 3));

    Hoss.Features.Rematch.RematchDecider.NewGame(withTokens, NextGame).Should().Equal(
      new V1.GameCreated(NextGame),
      JoinedV2(1, "Ann", Team.NorthSouth, 0, "ANN"),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
      JoinedV2(3, "Cid", Team.NorthSouth, 2, "CID"),
      JoinedV2(4, "Dee", Team.EastWest, 3, seatTokenHash: null));
  }

  [Fact]
  public void Open_the_new_game_in_the_lobby_with_nobody_ready_and_no_score()
  {
    var next = HossGame.Fold(null, Hoss.Features.Rematch.RematchDecider.NewGame(Given(Won), NextGame));

    next.Id.Should().Be(NextGame.StreamKey);
    next.Stage.Should().Be(GameStage.Lobby);
    next.IsFull.Should().BeTrue();
    next.Players.Should().OnlyContain(p => !p.Ready);
    next.Scores.Should().Be(GameScore.Zero);
    next.History.Should().BeEmpty();
    next.Dealer.Should().BeNull();
  }

  [Fact]
  public void Seat_the_bots_again_as_bots_at_the_same_level()
  {
    var withBots = Given(
      Created,
      Joined(1, "Ann", Team.NorthSouth, 0),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
      Joined(3, "Cid", Team.NorthSouth, 2),
      new V1.BotSeated(new PlayerId(4), "Bix", Team.EastWest, new Seat(3), BotLevel.Medium));

    Hoss.Features.Rematch.RematchDecider.NewGame(withBots, NextGame).Should().Equal(
      new V1.GameCreated(NextGame),
      JoinedV2(1, "Ann", Team.NorthSouth, 0, seatTokenHash: null),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
      JoinedV2(3, "Cid", Team.NorthSouth, 2, seatTokenHash: null),
      new V1.BotSeated(new PlayerId(4), "Bix", Team.EastWest, new Seat(3), BotLevel.Medium));
  }
}
