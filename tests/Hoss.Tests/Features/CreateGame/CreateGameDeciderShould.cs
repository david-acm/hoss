using Hoss.Domain;
using Hoss.Features.CreateGame;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Features.CreateGame;

public class CreateGameDeciderShould
{
  [Fact]
  public void Open_an_empty_lobby_under_the_given_code() =>
    CreateGameDecider.Decide(new Hoss.Features.CreateGame.CreateGame(new GameId(1234)))
      .Should().Equal(new V1.GameCreated(new GameId(1234)));
}
