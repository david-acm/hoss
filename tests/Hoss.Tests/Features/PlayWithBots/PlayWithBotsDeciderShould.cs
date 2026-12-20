using Hoss.Domain;
using Hoss.Features.PlayWithBots;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Features.PlayWithBots;

/// <summary>
/// One call to a table of bots: the events the app's six calls used to append (create, join, a partner bot, two
/// opponents, ready), judged by the same deciders, all or nothing.
/// </summary>
public class PlayWithBotsDeciderShould
{
  private static readonly GameId Code = new(424242);

  private static IReadOnlyList<object> Decide(string name = "Ana", BotLevel level = BotLevel.Medium, Team team = Team.NorthSouth, bool learn = false) =>
    PlayWithBotsDecider.Decide(new Hoss.Features.PlayWithBots.PlayWithBots(name, level, team, learn), Code, "hash");

  [Fact]
  public void Create_the_game_seat_the_person_then_a_partner_and_two_opponents_then_ready_up()
  {
    var events = Decide();

    events.Should().HaveCount(6);
    events[0].Should().Be(new V1.GameCreated(Code));
    events[1].Should().Be(new V2.PlayerJoinedV2(new PlayerId(1), "Ana", Team.NorthSouth, new Seat(0), "hash"));
    events.OfType<V1.BotSeated>().Select(b => (b.PlayerId.Value, b.Team, b.Seat.Number, b.Level)).Should().Equal(
      (2, Team.NorthSouth, 2, BotLevel.Medium), (3, Team.EastWest, 1, BotLevel.Medium), (4, Team.EastWest, 3, BotLevel.Medium));
    events[5].Should().Be(new V1.PlayerReady(new PlayerId(1)));
  }

  [Fact]
  public void Leave_the_table_ready_for_the_opposing_bot_on_seat_1_to_deal()
  {
    var game = HossGame.Fold(null, Decide());

    game.Stage.Should().Be(GameStage.ReadyToDeal);
    game.Dealer.Should().Be(new Seat(1));
    game.Players.Where(p => p.Bot is not null).Should().HaveCount(3);
    game.Players.Should().OnlyContain(p => p.Ready);
  }

  [Fact]
  public void Seat_the_person_on_the_team_they_chose()
  {
    var game = HossGame.Fold(null, Decide(team: Team.EastWest, level: BotLevel.Hard));

    game.Players.Single(p => p.Bot is null).Seat.Should().Be(new Seat(1));
    game.Players.Where(p => p.Bot is not null).Should().OnlyContain(p => p.Bot == BotLevel.Hard);
  }

  [Fact]
  public void Make_the_learner_the_first_dealer_against_easy_bots_whatever_was_asked()
  {
    var game = HossGame.Fold(null, Decide(level: BotLevel.Hard, team: Team.NorthSouth, learn: true));

    var learner = game.Players.Single(p => p.Bot is null);
    learner.Seat.Should().Be(new Seat(1));
    game.Dealer.Should().Be(learner.Seat, "the lesson's first move is the learner's deal (#244)");
    game.Players.Where(p => p.Bot is not null).Should().OnlyContain(p => p.Bot == BotLevel.Easy);
  }

  [Fact]
  public void Keep_nothing_when_the_name_is_missing()
  {
    Decide(name: "  ").Should().Equal(new PlayerNameRequired());
  }

  [Fact]
  public void Keep_nothing_for_an_unknown_level()
  {
    Decide(level: (BotLevel)42).Should().Equal(new UnknownBotLevel((BotLevel)42));
  }
}
