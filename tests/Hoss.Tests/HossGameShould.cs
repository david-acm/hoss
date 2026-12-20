using System.Text.Json;
using Hoss.Domain;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests;

public class HossGameShould
{
  [Fact]
  public void Open_an_empty_lobby_keyed_by_the_stream()
  {
    var game = Given(Created);

    game.Id.Should().Be("hoss-4242");
    game.GameId.Should().Be(Code);
    game.Players.Should().BeEmpty();
    game.IsFull.Should().BeFalse();
    game.EveryoneReady.Should().BeFalse();
    game.Hands.Should().BeEmpty();
  }

  [Fact]
  public void Seat_joined_players_in_join_order()
  {
    var game = Given(Created, Joined(1, "Ann", Team.NorthSouth, 0), Joined(2, "Bob", Team.NorthSouth, 2));

    game.Players.Should().Equal(
      new SeatedPlayer(new PlayerId(1), "Ann", new Seat(0), Ready: false),
      new SeatedPlayer(new PlayerId(2), "Bob", new Seat(2), Ready: false));
    game.FreeSeats(Team.NorthSouth).Should().BeEmpty();
    game.FreeSeats(Team.EastWest).Should().Equal(new Seat(1), new Seat(3));
  }

  [Fact]
  public void Mark_a_player_ready()
  {
    var game = Given(Created, Joined(1, "Ann", Team.EastWest, 1), Ready(1));

    game.Player(new PlayerId(1))!.Ready.Should().BeTrue();
    game.Player(new PlayerId(2)).Should().BeNull();
  }

  [Fact]
  public void Be_full_with_four_seated_and_everyone_ready_once_all_four_are_ready()
  {
    var full = Given(FullTable);
    full.IsFull.Should().BeTrue();
    full.EveryoneReady.Should().BeFalse();

    var threeReady = HossGame.Fold(full, [Ready(1), Ready(2), Ready(3)]);
    threeReady.EveryoneReady.Should().BeFalse();

    HossGame.Fold(threeReady, [Ready(4)]).EveryoneReady.Should().BeTrue();
  }

  [Fact]
  public void Ignore_error_events_when_folding()
  {
    var game = Given(Created, new TeamFull(Team.NorthSouth), new PlayerNotInGame(new PlayerId(9)));

    game.Players.Should().BeEmpty();
  }

  [Fact]
  public void Refuse_to_fold_a_stream_that_does_not_start_with_GameCreated() =>
    FluentActions.Invoking(() => Given(Ready(1))).Should().Throw<InvalidOperationException>();

  [Fact]
  public void Round_trip_hands_through_json_keyed_by_seat_number()
  {
    var game = Given(Created) with
    {
      Hands = new Dictionary<Seat, IReadOnlyList<Card>> { [new Seat(2)] = [Card.Parse("JS"), Card.Parse("10H")] },
    };

    var json = JsonSerializer.Serialize(game);
    var back = JsonSerializer.Deserialize<HossGame>(json)!;

    json.Should().Contain("""
      "Hands":{"2":["JS","10H"]}
      """);
    back.Hands.Should().ContainKey(new Seat(2)).WhoseValue.Should().Equal(Card.Parse("JS"), Card.Parse("10H"));
  }
}
