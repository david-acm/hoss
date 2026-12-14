using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

public sealed class ReactionStageShould
{
  private static readonly DateTimeOffset T0 = new(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

  private static Reaction Seat(int seat, string text = "Aha!") => new(ReactionKind.TrickWon, seat, ReactionMood.Cheer, text);

  private static Reaction Centre(string text = "Set!") => new(ReactionKind.Set, null, ReactionMood.Cheer, text);

  [Fact]
  public void HoldABubbleThenFadeItThenLetItGo()
  {
    var stage = new ReactionStage();

    stage.Add([Seat(1)], T0).Should().ContainSingle().Which.Leaving(T0).Should().BeFalse();

    stage.At(T0 + ReactionStage.Hold).Should().ContainSingle().Which.Leaving(T0 + ReactionStage.Hold).Should().BeTrue();
    stage.At(T0 + ReactionStage.Hold + ReactionStage.Fade).Should().BeEmpty();
  }

  /// <summary>The owner's decision: a shout holds 1.8 s (it was 1.2 s, too quick to read), then fades as before.</summary>
  [Fact]
  public void HoldAShoutLongEnoughToReadIt()
  {
    var stage = new ReactionStage();
    stage.Add([Seat(1)], T0);

    ReactionStage.Hold.Should().Be(TimeSpan.FromMilliseconds(1800));
    ReactionStage.Fade.Should().Be(TimeSpan.FromMilliseconds(350));
    stage.At(T0 + TimeSpan.FromMilliseconds(1500)).Should().ContainSingle()
      .Which.Leaving(T0 + TimeSpan.FromMilliseconds(1500)).Should().BeFalse("a shout still holds after a second and a half");
  }

  /// <summary>The bubble's CSS fade-out must end before the stage lets it go, whatever the motion pace.</summary>
  [Fact]
  public void FinishTheBubblesFadeOutBeforeItGoesInEveryTheme()
  {
    foreach (var theme in Hoss.Ui.Theme.HossThemes.All)
      CardMotion.Ms(theme.Palette.MotionReactionOut).Should().BeLessThanOrEqualTo(ReactionStage.Fade, theme.Name);
  }

  [Fact]
  public void KeepOneBubblePerSeatTheNewestWins()
  {
    var stage = new ReactionStage();
    stage.Add([Seat(1, "Aha!"), Seat(2, "Mine!")], T0);

    var shown = stage.Add([Seat(1, "Gimme!")], T0 + TimeSpan.FromMilliseconds(300));

    shown.Select(s => (s.Reaction.Seat, s.Reaction.Text)).Should().BeEquivalentTo([((int?)1, "Gimme!"), ((int?)2, "Mine!")]);
  }

  [Fact]
  public void LetACentreBurstSweepTheSeatsAndHushThemWhileItHolds()
  {
    var stage = new ReactionStage();
    stage.Add([Seat(1), Seat(2)], T0);

    stage.Add([Centre()], T0 + TimeSpan.FromMilliseconds(100)).Should().ContainSingle().Which.Reaction.Centre.Should().BeTrue();
    stage.Add([Seat(3)], T0 + TimeSpan.FromMilliseconds(600)).Should().ContainSingle().Which.Reaction.Centre.Should().BeTrue();

    var later = T0 + TimeSpan.FromMilliseconds(100) + ReactionStage.Hold;
    stage.Add([Seat(3)], later).Select(s => s.Reaction.Seat).Should().Contain(3, "once the burst fades the seats may speak again");
  }

  [Fact]
  public void ReplaceACentreBurstWithANewerOne()
  {
    var stage = new ReactionStage();
    stage.Add([Centre("Set!")], T0);

    stage.Add([Centre("Victory!")], T0 + TimeSpan.FromMilliseconds(200)).Should().ContainSingle()
      .Which.Reaction.Text.Should().Be("Victory!");
  }

  [Fact]
  public void GiveEachShowingItsOwnKey()
  {
    var stage = new ReactionStage();
    var first = stage.Add([Seat(1)], T0).Single().Id;

    stage.Add([Seat(1)], T0 + TimeSpan.FromMilliseconds(10)).Single().Id.Should().NotBe(first);
  }

  [Fact]
  public void RememberTheLastWordEachSeatSaid()
  {
    var stage = new ReactionStage();
    stage.Add([Seat(1, "Aha!"), Centre("Set!")], T0);
    stage.Add([Seat(2, "Mine!")], T0 + ReactionStage.Hold);

    stage.LastSaid.Should().BeEquivalentTo(new Dictionary<int, string> { [Reactions.CentreKey] = "Set!", [2] = "Mine!" },
      "a hushed seat said nothing");
  }

  [Fact]
  public void SayWhenItNextChangesByItself()
  {
    var stage = new ReactionStage();
    stage.NextChange(T0).Should().BeNull();

    stage.Add([Seat(1)], T0);

    stage.NextChange(T0).Should().Be(T0 + ReactionStage.Hold);
    stage.NextChange(T0 + ReactionStage.Hold).Should().Be(T0 + ReactionStage.Hold + ReactionStage.Fade);
  }
}
