using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

/// <summary>
/// When the reaction fan's one-time peek waits, shows and tucks back, without a page or a clock. What a calm table is comes
/// from ReactionHintShould; the page's own part and what is drawn are ReactionPeekShould's.
/// </summary>
public sealed class FanPeekShould
{
  private readonly FanPeek _peek = new();

  /// <summary>This device hasn't seen the peek, and the table is calm: the wait it starts.</summary>
  private FanPeekWait StartWaiting()
  {
    _peek.Read(seen: false);
    return _peek.Follow(calm: true)!;
  }

  private void ShowThePeek()
  {
    _peek.Ends(StartWaiting(), calm: true).Should().BeTrue();
    _peek.Show(calm: true).Should().BeTrue();
  }

  [Fact]
  public void AskTheDevicesMemoryOnceAndOnlyWhenThePlayerCanReact()
  {
    _peek.State.Should().Be(ReactionPeek.Unknown);

    _peek.AsksMemory(canReact: false).Should().BeFalse();
    _peek.AsksMemory(canReact: true).Should().BeTrue();
    _peek.AsksMemory(canReact: true).Should().BeFalse("the answer is on its way");
  }

  [Fact]
  public void WaitForNothingBeforeTheMemoryAnswers()
  {
    _peek.Follow(calm: true).Should().BeNull();
    _peek.State.Should().Be(ReactionPeek.Unknown);
  }

  [Fact]
  public void NeverPeekAgainOnADeviceThatHasSeenIt()
  {
    _peek.Read(seen: true);

    _peek.State.Should().Be(ReactionPeek.Seen);
    _peek.Follow(calm: true).Should().BeNull();
  }

  [Fact]
  public void StartOneWaitOnACalmTable()
  {
    _peek.Read(seen: false);
    _peek.State.Should().Be(ReactionPeek.Due);
    _peek.Follow(calm: false).Should().BeNull();

    _peek.Follow(calm: true)!.For.Should().Be(ReactionHint.Wait);
    _peek.Follow(calm: true).Should().BeNull("one wait at a time");
  }

  [Fact]
  public void PeekWhenTheWaitEndsOnATableStillCalm()
  {
    var wait = StartWaiting();

    _peek.Ends(wait, calm: true).Should().BeTrue();
    _peek.State.Should().Be(ReactionPeek.Due, "the device writes it down first");
    _peek.Show(calm: true).Should().BeTrue();

    _peek.State.Should().Be(ReactionPeek.Now);
  }

  [Fact]
  public void CallTheWaitOffWhenTheTableStopsBeingCalm()
  {
    var first = StartWaiting();
    _peek.Follow(calm: false);
    var second = _peek.Follow(calm: true)!;

    _peek.Ends(first, calm: true).Should().BeFalse("calm again, but its own wait has just begun");
    _peek.Ends(second, calm: true).Should().BeTrue();
  }

  [Fact]
  public void WaitAnewAfterAWaitThatEndedAtABadMoment()
  {
    var wait = StartWaiting();

    _peek.Ends(wait, calm: false).Should().BeFalse();

    _peek.State.Should().Be(ReactionPeek.Due);
    _peek.Follow(calm: true).Should().NotBeNull();
  }

  [Fact]
  public void WaitOnceMoreWhileSomethingStillMoves()
  {
    var wait = StartWaiting();
    _peek.Ends(wait, calm: true).Should().BeTrue();

    var again = _peek.Follow(calm: true)!;

    again.For.Should().Be(ReactionHint.Wait);
    _peek.Ends(wait, calm: true).Should().BeFalse();
    _peek.Ends(again, calm: true).Should().BeTrue();
  }

  [Fact]
  public void ShowNothingWhenTheTableChangedWhileTheDeviceWroteItDown()
  {
    _peek.Ends(StartWaiting(), calm: true).Should().BeTrue();

    _peek.Show(calm: false).Should().BeFalse();

    _peek.State.Should().Be(ReactionPeek.Due);
  }

  [Fact]
  public void TuckBackOnceAndForGood()
  {
    ShowThePeek();
    _peek.Follow(calm: true).Should().BeNull();
    _peek.State.Should().Be(ReactionPeek.Now, "a calm table leaves it up");

    _peek.TuckBack().Should().BeTrue();
    _peek.TuckBack().Should().BeFalse("it was tapped, or its time was over, already");

    _peek.State.Should().Be(ReactionPeek.Seen);
    _peek.Follow(calm: true).Should().BeNull();
  }

  [Fact]
  public void TuckBackAtOnceWhenTheTableStopsBeingCalm()
  {
    ShowThePeek();

    _peek.Follow(calm: false).Should().BeNull();

    _peek.State.Should().Be(ReactionPeek.Seen);
  }

  [Fact]
  public void StayDueWhenTheFanIsOpenedBeforeItPeeked()
  {
    _peek.Read(seen: false);

    _peek.TuckBack().Should().BeFalse();

    _peek.State.Should().Be(ReactionPeek.Due);
  }

  [Fact]
  public void DoNothingOnceThePlayerHasLeft()
  {
    var wait = StartWaiting();

    _peek.Leave();

    _peek.Ends(wait, calm: true).Should().BeFalse();
    _peek.Follow(calm: true).Should().BeNull("a page still drawing as it goes away must not mark the peek as seen");
  }
}
