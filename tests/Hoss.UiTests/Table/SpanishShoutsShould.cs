using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.QuickReactions;
using Hoss.Ui.Components;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The table's shouts in Spanish (Table/SpanishShouts; the owner: fresh lines in the same moods, not translations): every
/// moment, the season's, the bots' and the quick reactions' have Spanish words of their own, as short and as clean as the
/// English, and a Spanish table says them.
/// </summary>
public sealed class SpanishShoutsShould : UiTest
{
  private static readonly string[] Unwelcome = ["god", "dios", "damn", "hell", "mierda", "carajo", "diablo"];

  private static void ShortCleanAndApproved(WordList list, int min, int max, string what)
  {
    list.Words.Count.Should().BeInRange(min, max, what);
    list.Words.Should().OnlyHaveUniqueItems(what);
    list.Words.Should().OnlyContain(w => w.Length <= 18, $"a bubble holds a short shout ({what})");
    list.Words.Should().NotContain(w => Unwelcome.Any(bad => w.Contains(bad, StringComparison.OrdinalIgnoreCase)), what);
    foreach (var shout in list.Shouts.Where(s => s.Emoji is not null))
      ReactionsShould.ApprovedEmoji.Should().Contain(shout.Emoji, shout.Text);
    list.Shouts.Where(s => s.Alone).Should().NotContain(s => !s.Spoken.Any(char.IsLetter), $"an emoji alone is read out in words ({what})");
  }

  [Fact]
  public void HaveSpanishWordsOfTheirOwnForEveryMomentInItsMood()
  {
    var english = ReactionWords.All.SelectMany(l => l.Shouts).Select(s => s.Spoken).ToHashSet();

    foreach (var moment in ReactionWords.All)
    {
      var spanish = SpanishShouts.Of(moment);
      spanish.Should().NotBeSameAs(moment);
      spanish.Mood.Should().Be(moment.Mood, "said in the moment's own mood");
      ShortCleanAndApproved(spanish, 4, 8, moment.Words[0]);
      spanish.Shouts.Select(s => s.Spoken).Should().NotContain(w => english.Contains(w), "fresh Spanish lines, not English ones");
    }

    var shouts = SpanishShouts.All.SelectMany(l => l.Shouts).ToList();
    shouts.Count(s => s.Emoji is null).Should().BeGreaterThan(shouts.Count / 2, "the table still talks");
  }

  [Fact]
  public void SayTheOwnersChosenLines()
  {
    SpanishShouts.Of(TrickWords.Winner).Words.Should().Contain(["¡Pa' acá!", "¡Dámela! 🙌"]).And.NotContain("¡Para acá!");
    foreach (var groan in new[] { TrickWords.Loser, SetWords.Ours, GameOverWords.Lost })
      SpanishShouts.Of(groan).Words.Should().Contain("¡Miércoles!", "Dang it!").And.NotContain("¡Rayos!");
    SpanishShouts.Of(TrumpedWords.Victim).Words.Should().Contain("¡Grosero!", "Rude!").And.NotContain("¡Qué descaro!");
    SpanishShouts.Christmas.Values.SelectMany(s => s).Select(s => s.Text).Should()
      .Contain("¡Pamplinas!", "Bah, humbug!").And.NotContain("¡Bah, qué lata!");
    foreach (var moment in new[] { TrickWords.Loser, TrumpedWords.Victim, SetWords.Ours, GameOverWords.Lost })
      SpanishShouts.Christmas[moment].Select(s => s.Text).Should().Contain("¡Pamplinas!");
  }

  [Fact]
  public void AddSpanishChristmasShoutsInSeasonOnly()
  {
    TrickWords.Winner.In(Season.Christmas, Language.Spanish).Words.Should().Contain("¡Jo, jo, jo!")
      .And.Contain(SpanishShouts.Of(TrickWords.Winner).Words, "the usual words stay");
    TrickWords.Winner.In(Season.None, Language.Spanish).Should().BeSameAs(SpanishShouts.Of(TrickWords.Winner));
    foreach (var list in SpanishShouts.AllAtChristmas)
      ShortCleanAndApproved(list, 4, 10, list.Words[0]);
    SpanishShouts.Christmas.Values.SelectMany(s => s).Should().OnlyContain(s => s.Emoji == null, "words, so they read in the display face");
  }

  [Fact]
  public void SayTheSpanishWordsAtASpanishTable()
  {
    var spanish = SpanishShouts.Of(TrickWords.Winner).Words.Concat(SpanishShouts.Of(TrickWords.Loser).Words).ToHashSet();

    var said = Enumerable.Range(1, 60).SelectMany(hand => DetectTrick(hand, Words.Spanish)).Select(r => r.Text).ToList();

    said.Should().NotBeEmpty("over sixty tricks the table says something").And.OnlyContain(w => spanish.Contains(w), "the winner cheers and the losers groan, in Spanish");
  }

  [Fact]
  public void SayWhichSuitASeatHasNoneOfInSpanish() =>
    VoidWords.For(Suit.Spades, Language.Spanish).Words.Should().Equal($"¡No tengo {CardText.Symbol(Suit.Spades)}!");

  [Fact]
  public void GiveEveryBotSpanishLinesOfItsOwn()
  {
    foreach (var voice in BotVoices.All)
    {
      var lines = voice.LinesIn(Language.Spanish);
      lines.Keys.Should().BeEquivalentTo(Enum.GetValues<ReactionMood>(), voice.Name);
      foreach (var (mood, list) in lines)
      {
        list.Mood.Should().Be(mood);
        list.Words.Should().NotIntersectWith(voice.Lines[mood].Words, $"{voice.Name} speaks Spanish");
        ShortCleanAndApproved(list, 2, 4, $"{voice.Name} {mood}");
      }
    }
  }

  [Fact]
  public void LetABotSayItsSpanishLinesAtASpanishTable()
  {
    var bix = BotVoices.Bix.LinesIn(Language.Spanish)[ReactionMood.Cheer].Words;
    var said = new Reaction(ReactionKind.TrickWon, 1, ReactionMood.Cheer, "¡Ajá!");

    var spoken = Enumerable.Range(1, 40)
      .Select(hand => BotVoices.Speak(said, TableView.For(WithBix(AnasTurnToFollowSpades()) with { HandNumber = hand }, 1, Words.Spanish)).Text)
      .ToList();

    spoken.Where(t => t != "¡Ajá!").Should().NotBeEmpty().And.OnlyContain(t => bix.Contains(t));
  }

  [Fact]
  public void SayTheQuickReactionsInSpanish()
  {
    var translated = QuickReactions.All.Except(QuickReactionWords.EnglishOnly).ToList();

    translated.Select(id => QuickReactionWords.ShoutOf(id, Language.Spanish)!.Text).Should()
      .Equal("¡Bien!", "Perdón, pareja", "Bien jugado", "Ups", "👀", "😅", "🎉", "¡Te toca!");
    translated.Select(id => QuickReactionWords.ShoutOf(id, Language.Spanish)!.Spoken).Should()
      .NotIntersectWith(translated.Select(id => QuickReactionWords.ShoutOf(id)!.Spoken), "each one read out in Spanish");
    QuickReactionWords.For(2, QuickReactions.Oops, Language.Spanish)!.Text.Should().Be("Ups");
  }

  /// <summary>
  /// The classic table reactions (#370) are English idioms the issue asks not to translate: a Spanish fan leaves them
  /// out, and one said by an English player still shows at a Spanish table, in the words that were said.
  /// </summary>
  [Fact]
  public void LeaveTheEnglishOnlyReactionsOutOfTheSpanishFanButShowThemWhenSaid()
  {
    string[] spanishFan = ["nice", "sorry-partner", "well-played", "oops", "eyes", "phew", "party", "your-turn"];

    QuickReactionWords.Offered(Language.Spanish).Should().Equal(spanishFan);
    QuickReactionWords.For(3, QuickReactions.BlessYourHeart, Language.Spanish)!.Text.Should().Be("Bless your heart.");

    var cut = Render<ReactionFan>(p => p.Add(f => f.Open, true).AddCascadingValue(Words.Spanish));

    cut.FindAll("[data-testid=reaction-fan] button").Select(b => b.GetAttribute("data-testid")).Should()
      .Equal(spanishFan.Select(id => $"quick-{id}"));
  }

  /// <summary>
  /// An English-only reaction said at a Spanish table is marked as English, so a screen reader reads it in an English
  /// voice; the Spanish ones, and every shout at an English table, carry no mark of their own (the page's language).
  /// </summary>
  [Fact]
  public void MarkAnEnglishReactionAtASpanishTableAsEnglish()
  {
    WordsOf(QuickReactionWords.For(3, QuickReactions.BlessYourHeart, Language.Spanish)!).GetAttribute("lang").Should().Be("en");
    WordsOf(QuickReactionWords.For(3, QuickReactions.Oops, Language.Spanish)!).HasAttribute("lang").Should().BeFalse();
    WordsOf(QuickReactionWords.For(3, QuickReactions.BlessYourHeart)!).HasAttribute("lang").Should().BeFalse();
  }

  private AngleSharp.Dom.IElement WordsOf(Reaction said) =>
    Render<ReactionBubble>(p => p.Add(b => b.Reaction, said)).Find("[data-testid=reaction] .words");

  [Fact]
  public void OfferTheQuickReactionsInSpanishInTheFan()
  {
    var cut = Render<ReactionFan>(p => p.Add(f => f.Open, true).AddCascadingValue(Words.Spanish));

    cut.Find($"[data-testid=quick-{QuickReactions.SorryPartner}]").TextContent.Should().Be("Perdón, pareja");
    cut.Find($"[data-testid=quick-{QuickReactions.Party}]").GetAttribute("aria-label").Should().Be("¡Hurra!");
  }

  private static GameResponse WithBix(GameResponse game) => game with
  {
    Players = [.. game.Players.Select(p => p.Seat == 1 ? p with { Name = "Bix", Bot = BotLevel.Easy } : p)],
  };

  /// <summary>Ana takes an ordinary trick (K♠ over Ben's Q♠) in hand <paramref name="hand"/>, at a table in <paramref name="words"/>.</summary>
  private static IReadOnlyList<Reaction> DetectTrick(int hand, Words words) =>
    Reactions.Detect(
      TableView.For(Playing(hand: ["10H", "KS"], current: 0, leader: 1, plays: [(1, "QS"), (2, "9S"), (3, "10S")]) with { HandNumber = hand }, 1, words),
      TableView.For(Playing(hand: ["10H"], current: 0, leader: 0, plays: [],
        last: new TrickView(1, [new PlayView(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("10S")), new(0, Card.Parse("KS"))], WonBy: 0))
        with { HandNumber = hand, TricksTaken = new TricksView(NorthSouth: 1, EastWest: 1) }, 1, words),
      language: words.Language);
}
