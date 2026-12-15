using Hoss.Features.QuickReactions;
using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

/// <summary>The eight quick reactions as the bubble says them.</summary>
public sealed class QuickReactionWordsShould
{
  [Fact]
  public void SayEachReactionInTheOwnersWords() =>
    QuickReactions.All.Select(id => QuickReactionWords.ShoutOf(id)!.Text).Should()
      .Equal("Nice!", "Sorry, partner", "Well played", "Oops", "👀", "😅", "🎉", "Your turn!");

  [Fact]
  public void SpeakAQuickReactionFromItsSeat()
  {
    var said = QuickReactionWords.For(2, QuickReactions.Oops)!;

    (said.Kind, said.Seat, said.Mood, said.Text).Should().Be((ReactionKind.Quick, 2, ReactionMood.Groan, "Oops"));
  }

  [Fact]
  public void KnowNothingElse()
  {
    QuickReactionWords.ShoutOf("boo").Should().BeNull();
    QuickReactionWords.For(1, "boo").Should().BeNull();
  }
}
