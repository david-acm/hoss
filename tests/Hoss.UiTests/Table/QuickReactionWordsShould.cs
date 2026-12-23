using Hoss.Features.QuickReactions;
using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

/// <summary>The quick reactions as the bubble says them: the owner's eight, then the four classic table ones (#370).</summary>
public sealed class QuickReactionWordsShould
{
  [Fact]
  public void SayEachReactionInTheOwnersWords() =>
    QuickReactions.All.Select(id => QuickReactionWords.ShoutOf(id)!.Text).Should()
      .Equal("Nice!", "Sorry, partner", "Well played", "Oops", "👀", "😅", "🎉", "Your turn!",
        "Jiminy Christmas!", "Good night nurse!", "For Pete's sake!", "Bless your heart.");

  [Theory]
  [InlineData(QuickReactions.JiminyChristmas, ReactionMood.Wow)]
  [InlineData(QuickReactions.GoodNightNurse, ReactionMood.Wow)]
  [InlineData(QuickReactions.ForPetesSake, ReactionMood.Groan)]
  [InlineData(QuickReactions.BlessYourHeart, ReactionMood.Tease)]
  public void DrawEachClassicReactionInItsMood(string reaction, ReactionMood mood) =>
    QuickReactionWords.For(1, reaction)!.Mood.Should().Be(mood);

  [Fact]
  public void OfferEveryReactionInEnglish() =>
    QuickReactionWords.Offered(Hoss.Ui.Text.Language.English).Should().Equal(QuickReactions.All);

  [Fact]
  public void KeepTheClassicReactionsEnglishOnly() =>
    QuickReactionWords.EnglishOnly.Should().Equal(
      QuickReactions.JiminyChristmas, QuickReactions.GoodNightNurse, QuickReactions.ForPetesSake, QuickReactions.BlessYourHeart);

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
