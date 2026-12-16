using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The one-time peek of the reaction fan waits for a calm moment at the table: trick play with a trick already
/// collected, while the table waits on another seat. Never on your move, never before the first trick, never for
/// someone watching.
/// </summary>
public class ReactionHintShould
{
  private const int Ana = 1;

  private static GameResponse WaitingOnBen(TrickView? last = null) =>
    Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 1, leader: 1, plays: [], last: last);

  [Fact]
  public void FindItCalmWhileTheTableWaitsOnAnotherSeatAfterATrick()
  {
    ReactionHint.Calm(TableView.For(WaitingOnBen(), Ana)).Should().BeTrue();
  }

  [Fact]
  public void NeverFindYourOwnMoveCalm()
  {
    ReactionHint.Calm(TableView.For(AnasTurnToFollowSpades(), Ana)).Should().BeFalse();
  }

  [Fact]
  public void WaitForTheFirstTrickToBeCollected()
  {
    var first = WaitingOnBen() with { LastTrick = null, TricksTaken = new TricksView(0, 0) };

    ReactionHint.Calm(TableView.For(first, Ana)).Should().BeFalse();
  }

  [Theory]
  [InlineData(GameStage.Bidding)]
  [InlineData(GameStage.SelectingTrump)]
  [InlineData(GameStage.ReadyToDeal)]
  public void WaitForTrickPlay(GameStage stage)
  {
    ReactionHint.Calm(TableView.For(WaitingOnBen() with { Stage = stage }, Ana)).Should().BeFalse();
  }

  [Fact]
  public void NeverPeekForSomeoneWatching()
  {
    ReactionHint.Calm(TableView.For(WaitingOnBen(), playerId: null)).Should().BeFalse();
  }

  [Fact]
  public void PeekAFewSecondsInForAboutASecondAndAHalfShowingThreeReactions()
  {
    ReactionHint.Wait.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(2)).And.BeLessThanOrEqualTo(TimeSpan.FromSeconds(4));
    ReactionHint.Hold.Should().Be(TimeSpan.FromSeconds(1.5));
    ReactionHint.Chips.Should().Be(3);
  }
}
