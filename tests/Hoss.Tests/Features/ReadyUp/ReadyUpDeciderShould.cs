using Hoss.Domain;
using Hoss.Features.ReadyUp;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.ReadyUp;

public class ReadyUpDeciderShould
{
  private static IReadOnlyList<object> ReadyUp(HossGame state, int playerId) =>
    ReadyUpDecider.Decide(new Hoss.Features.ReadyUp.ReadyUp(new PlayerId(playerId)), state);

  [Fact]
  public void Mark_a_seated_player_ready() =>
    ReadyUp(Given(FullTable), 3).Should().Equal(Ready(3));

  [Fact]
  public void Let_a_player_ready_up_before_the_table_is_full() =>
    ReadyUp(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)), 1).Should().Equal(Ready(1));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    ReadyUp(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)), 2).Should().Equal(new PlayerNotInGame(new PlayerId(2)));

  [Fact]
  public void Reject_readying_up_twice() =>
    ReadyUp(Given([.. FullTable, Ready(2)]), 2).Should().Equal(new PlayerAlreadyReady(new PlayerId(2)));
}
