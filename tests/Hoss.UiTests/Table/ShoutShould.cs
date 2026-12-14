using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

public sealed class ShoutShould
{
  [Fact]
  public void ShowWordsThenTheirEmojiAndSpeakOnlyTheWords()
  {
    var shout = Shout.Say("Told you so!", "😏");

    (shout.Words, shout.Emoji, shout.Alone).Should().Be(("Told you so!", "😏", false));
    shout.Text.Should().Be("Told you so! 😏");
    shout.Spoken.Should().Be("Told you so!", "the reader says the words, not \"smirking face\"");
  }

  [Fact]
  public void ShowAnEmojiAloneAndSpeakItsLabel()
  {
    var shout = Shout.Only("😎", "Too cool!");

    (shout.Words, shout.Emoji, shout.Alone).Should().Be(("", "😎", true));
    shout.Text.Should().Be("😎");
    shout.Spoken.Should().Be("Too cool!");
  }

  [Fact]
  public void ShowPlainWordsAsTheyAre()
  {
    Shout shout = "Aha!";

    shout.Emoji.Should().BeNull();
    (shout.Words, shout.Alone, shout.Text, shout.Spoken).Should().Be(("Aha!", false, "Aha!", "Aha!"));
  }
}
