using Hoss.Ui;

namespace Hoss.UiTests;

public sealed class GameLinkShould
{
  [Fact]
  public void Route_a_public_game_link_to_its_lobby()
  {
    GameLink.Route(new Uri("https://playhoss.app/games/123456")).Should().Be("/games/123456");
  }

  [Theory]
  [InlineData("http://playhoss.app/games/123456")]
  [InlineData("https://example.com/games/123456")]
  [InlineData("https://playhoss.app/games/not-a-number")]
  [InlineData("https://playhoss.app/games/123456/play")]
  [InlineData("https://playhoss.app/privacy")]
  public void Ignore_links_that_are_not_public_game_lobbies(string address)
  {
    GameLink.Route(new Uri(address)).Should().BeNull();
  }
}
