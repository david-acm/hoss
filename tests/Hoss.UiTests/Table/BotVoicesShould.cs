using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// Ada, Bix, Cleo and Dot as characters (the BotVoices flag): their own face on the badge and now and then a line of
/// their own. Words and a face only, warm and short; with the flag off bots look and talk as before.
/// </summary>
public sealed class BotVoicesShould : UiTest
{
  /// <summary>Ana's table with Ben's seat (left) played by Bix and Cy's (top) by Dot.</summary>
  private static GameResponse WithBots(GameResponse game) => game with
  {
    Players = [.. game.Players.Select(p => p.Seat switch
    {
      1 => p with { Name = "Bix", Bot = BotLevel.Easy },
      2 => p with { Name = "Dot", Bot = BotLevel.Medium },
      _ => p,
    })],
  };

  [Fact]
  public void GiveEveryBotNameAVoiceAndAFaceOfItsOwn()
  {
    BotVoices.All.Select(v => v.Name).Should().Equal(BotRoster.Names);
    BotVoices.All.Select(v => v.Face).Should().OnlyHaveUniqueItems();
  }

  [Fact]
  public void KeepEveryLineShortVariedAndFamilyFriendly()
  {
    foreach (var voice in BotVoices.All)
    {
      voice.Lines.Keys.Should().BeEquivalentTo(Enum.GetValues<ReactionMood>(), $"{voice.Name} has a word for every mood");
      foreach (var (mood, lines) in voice.Lines)
      {
        lines.Mood.Should().Be(mood);
        lines.Words.Count.Should().BeInRange(2, 4);
        lines.Words.Should().OnlyHaveUniqueItems().And.OnlyContain(w => w.Length <= 18, "a bubble holds a short shout");
        lines.Words.Should().NotContain(w => w.Contains("god", StringComparison.OrdinalIgnoreCase)
          || w.Contains("damn", StringComparison.OrdinalIgnoreCase) || w.Contains("hell", StringComparison.OrdinalIgnoreCase));
        lines.Shouts.Select(s => s.Emoji).OfType<string>().Should().BeSubsetOf(["🙌"], "only owner-approved emoji");
      }
    }
  }

  [Fact]
  public void LeaveAPersonsWordsAlone()
  {
    var view = TableView.For(WithBots(AnasTurnToFollowSpades()), 1);
    var said = new Reaction(ReactionKind.TrickWon, 3, ReactionMood.Cheer, "Aha!");   // Dee, a person

    BotVoices.Speak(said, view).Should().Be(said);
  }

  [Fact]
  public void LeaveAPersonNamedLikeABotAlone()
  {
    var game = AnasTurnToFollowSpades();
    game = game with { Players = [.. game.Players.Select(p => p.Seat == 3 ? p with { Name = "Ada" } : p)] };

    BotVoices.Of(TableView.For(game, 1).At(3)).Should().BeNull();
  }

  [Fact]
  public void SaySomeOfABotsShoutsInItsOwnWordsTheSameOnEveryScreen()
  {
    var spoken = Enumerable.Range(1, 40).Select(hand =>
    {
      var game = WithBots(AnasTurnToFollowSpades()) with { HandNumber = hand };
      var said = new Reaction(ReactionKind.TrickWon, 1, ReactionMood.Cheer, "Aha!");
      var mine = BotVoices.Speak(said, TableView.For(game, 1));
      mine.Should().Be(BotVoices.Speak(said, TableView.For(game, 3)), "Dee's screen hears what Ana's does");
      return mine.Text;
    }).ToList();

    spoken.Count(t => t == "Aha!").Should().BeInRange(8, 32, "about every other time the table's own word");
    spoken.Where(t => t != "Aha!").Should().OnlyContain(t => BotVoices.Bix.Lines[ReactionMood.Cheer].Words.Contains(t));
  }

  [Fact]
  public void LetABotSayWhichSuitItHasNoneOfInTheTablesWords()
  {
    var said = new Reaction(ReactionKind.Void, 1, ReactionMood.Tease, VoidWords.For(Suit.Spades).Shouts[0]);   // Bix

    var spoken = Enumerable.Range(1, 20)
      .Select(hand => BotVoices.Speak(said, TableView.For(WithBots(AnasTurnToFollowSpades()) with { HandNumber = hand }, 1)));

    spoken.Should().OnlyContain(r => r == said, "a void is a fact about the cards, said the same by people and bots");
  }

  [Fact]
  public void DrawThePlainBotMarkWithTheFlagOff()
  {
    var cut = OpenTable();

    cut.FindAll(".seats [data-testid=bot-marker]").Should().HaveCount(2).And.OnlyContain(m => !m.HasAttribute("data-face"));
  }

  [Fact]
  public void DrawEachBotsOwnFaceWithTheFlagOn()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.BotVoices] = true });

    var cut = OpenTable();

    cut.Find("[data-testid=table-seat-left] [data-testid=bot-marker]").GetAttribute("data-face").Should().Be("bright");
    cut.Find("[data-testid=table-seat-top] [data-testid=bot-marker]").GetAttribute("data-face").Should().Be("warm");
    cut.Find("[data-testid=table-seat-left] [data-testid=bot-marker]").GetAttribute("aria-label").Should().Be("Easy bot",
      "a face is a look; the level still says how it plays");
  }

  [Fact]
  public void DrawADifferentFaceForEachBot()
  {
    var faces = Enum.GetValues<BotFace>().Select(face =>
      Render<BotMarker>(p => p.Add(m => m.Level, BotLevel.Easy).Add(m => m.Face, face)).Find("svg").InnerHtml).ToList();
    var plain = Render<BotMarker>(p => p.Add(m => m.Level, BotLevel.Easy)).Find("svg").InnerHtml;

    faces.Append(plain).Should().OnlyHaveUniqueItems();
  }

  private IRenderedComponent<Game> OpenTable()
  {
    Api.Game = WithBots(AnasTurnToFollowSpades());
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=table-seat-left] [data-testid=bot-marker]"));
    return cut;
  }
}
