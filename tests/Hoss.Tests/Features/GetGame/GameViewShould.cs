using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.GetGame;

public class GameViewShould
{
  private static IReadOnlyList<Card> Cards(params string[] cards) => [.. cards.Select(Card.Parse)];

  // Hands are dealt by a later slice; until then, set them on the snapshot directly.
  private static readonly HossGame Dealt = Given(FullTable) with
  {
    Hands = new Dictionary<Seat, IReadOnlyList<Card>>
    {
      [new Seat(0)] = Cards("JS", "AS", "KS"),
      [new Seat(1)] = Cards("9H", "10H"),
      [new Seat(2)] = Cards("JC", "QD", "9D", "AH"),
      [new Seat(3)] = Cards("KC"),
    },
  };

  [Fact]
  public void Show_the_viewer_only_their_own_cards_and_a_count_for_every_seat()
  {
    var view = GameView.For(Dealt, viewer: new PlayerId(2));   // Bob, seat 1

    view.Hand.Should().Equal(Cards("9H", "10H"));
    view.Players.Select(p => (p.Seat, p.Cards)).Should().Equal((0, 3), (1, 2), (2, 4), (3, 1));
  }

  [Fact]
  public void Carry_the_stream_version_it_was_read_at() =>
    GameView.For(Dealt with { Version = 7 }, viewer: null).Version.Should().Be(7);

  [Fact]
  public void Show_no_cards_without_a_viewer()
  {
    var view = GameView.For(Dealt, viewer: null);

    view.Hand.Should().BeEmpty();
    view.Players.Select(p => p.Cards).Should().Equal(3, 2, 4, 1);
  }

  [Fact]
  public void Show_no_cards_to_a_viewer_who_is_not_seated() =>
    GameView.For(Dealt, viewer: new PlayerId(9)).Hand.Should().BeEmpty();

  [Fact]
  public void Show_the_lobby_with_no_cards_before_the_deal()
  {
    var view = GameView.For(Given(Created, Joined(1, "Ann", Team.EastWest, 1), Ready(1)), viewer: new PlayerId(1));

    view.Should().BeEquivalentTo(new GameResponse(
      Code.Value,
      [new PlayerView(1, "Ann", Team.EastWest, 1, Ready: true, Cards: 0)],
      EveryoneReady: false,
      Hand: []));
  }
}
