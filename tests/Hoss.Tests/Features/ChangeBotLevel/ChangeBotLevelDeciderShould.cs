using Hoss.Domain;
using Hoss.Features.Rematch;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Leaving;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.ChangeBotLevel;

public class ChangeBotLevelDeciderShould
{
  private static readonly PlayerId Ann = new(1);
  private static readonly PlayerId Cid = new(3);

  /// <summary>Ann (NS, 0) and Cid (NS, 2) are people in the lobby, Ada (EW, 1) and Bix (EW, 3) Easy bots; Ann is ready.</summary>
  private static readonly object[] MixedLobby =
  [
    Created, Joined(1, "Ann", Team.NorthSouth, 0), Bot(2, "Ada", Team.EastWest, 1), Joined(3, "Cid", Team.NorthSouth, 2),
    Bot(4, "Bix", Team.EastWest, 3), Ready(1),
  ];

  private static IReadOnlyList<object> Change(HossGame state, int seat, BotLevel level = BotLevel.Medium, int by = 1) =>
    Hoss.Features.ChangeBotLevel.ChangeBotLevelDecider.Decide(new Hoss.Features.ChangeBotLevel.ChangeBotLevel(new PlayerId(by), seat, level), state);

  [Theory]
  [InlineData(BotLevel.Easy)]
  [InlineData(BotLevel.Medium)]
  [InlineData(BotLevel.Hard)]
  public void Have_the_same_bot_take_its_seat_at_the_level_chosen(BotLevel level) =>
    Change(Given(MixedLobby), 1, level).Should().Equal(new V1.BotTookSeat(new Seat(1), "Ada", level, Ann));

  [Fact]
  public void Change_nothing_but_the_level()
  {
    var before = Given(MixedLobby);

    var after = HossGame.Fold(before, Change(before, 1, BotLevel.Hard));

    after.Stage.Should().Be(GameStage.Lobby);
    after.Players.Select(p => (p.Id, p.DisplayName, p.Seat, p.Ready, p.Left)).Should().Equal(before.Players.Select(p => (p.Id, p.DisplayName, p.Seat, p.Ready, p.Left)));
    after.Players.Select(p => p.Bot).Should().Equal(null, BotLevel.Hard, null, BotLevel.Easy);
  }

  [Fact]
  public void Let_anyone_seated_change_a_bot_of_either_team() =>
    Change(Given([Created, Joined(1, "Ann", Team.NorthSouth, 0), Bot(2, "Ada", Team.NorthSouth, 2), Joined(3, "Cid", Team.EastWest, 1)]), 2, by: 3)
      .Should().Equal(new V1.BotTookSeat(new Seat(2), "Ada", BotLevel.Medium, Cid));

  [Fact]
  public void Let_the_last_change_win()
  {
    var hard = HossGame.Fold(Given(MixedLobby), Change(Given(MixedLobby), 1, BotLevel.Hard));

    var medium = HossGame.Fold(hard, Change(hard, 1, BotLevel.Medium, by: 3));

    medium.Player(new PlayerId(2))!.Bot.Should().Be(BotLevel.Medium);
  }

  [Fact]
  public void Start_the_game_and_the_rematch_with_the_bot_at_its_new_level()
  {
    var lobby = Given(MixedLobby);
    var started = HossGame.Fold(lobby, [.. Change(lobby, 1, BotLevel.Hard), Ready(3)]);

    started.Stage.Should().Be(GameStage.ReadyToDeal);
    started.Player(new PlayerId(2))!.Bot.Should().Be(BotLevel.Hard);
    RematchDecider.NewGame(started, new GameId(4343)).Should().Contain(new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Hard));
  }

  [Fact]
  public void Reject_a_change_once_the_game_has_started() =>
    Change(Given([.. MixedLobby, Ready(3)]), 1).Should().Equal(new WrongStage(GameStage.Lobby, GameStage.ReadyToDeal));

  [Theory]
  [InlineData(0)]
  [InlineData(2)]
  public void Reject_a_seat_a_person_sits_in(int seat) => Change(Given(MixedLobby), seat).Should().Equal(new SeatNotABot(seat));

  [Theory]
  [InlineData(1)]
  [InlineData(7)]
  [InlineData(-1)]
  public void Reject_a_seat_with_nobody_in_it(int seat) =>
    Change(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)), seat).Should().Equal(new SeatNotABot(seat));

  [Fact]
  public void Reject_an_unknown_level() =>
    Change(Given(MixedLobby), 1, (BotLevel)7).Should().Equal(new UnknownBotLevel((BotLevel)7));

  [Fact]
  public void Reject_someone_not_seated() =>
    Change(Given(MixedLobby), 1, by: 9).Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Reject_a_change_in_a_bot_s_name() =>
    Change(Given(MixedLobby), 1, by: 4).Should().Equal(new NotAPerson(new PlayerId(4)));

  [Fact]
  public void Reject_a_player_who_left() =>
    Change(Given([.. MixedLobby, Ready(3), Left(Ann, 0)]), 1).Should().Equal(new PlayerLeftTheGame(Ann));
}
