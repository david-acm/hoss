using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The table's Christmas shouts (Table/ChristmasWords): in season they join the moments' own words, said in the same
/// mood and picked the same way; out of season (or with the Christmas flag off, which keeps the season out) the table
/// says only its usual words.
/// </summary>
public sealed class ChristmasWordsShould
{
  [Fact]
  public void AddHoHoHossAndBahHumbugToTheTricksInSeason()
  {
    TrickWords.Winner.In(Season.Christmas).Words.Should().Contain("Ho ho Hoss!")
      .And.Contain(TrickWords.Winner.Words, "the usual words stay");
    TrickWords.Loser.In(Season.Christmas).Words.Should().Contain("Bah, humbug!");
    TrickWords.Loser.In(Season.Christmas).Mood.Should().Be(TrickWords.Loser.Mood, "said in the moment's own mood");
  }

  [Fact]
  public void KeepEveryListAsItIsOutOfSeason()
  {
    foreach (var list in ReactionWords.All)
      list.In(Season.None).Should().BeSameAs(list);
    ReactionWords.All.SelectMany(l => l.Words).Should().NotContain(ChristmasWords.Shouts.Select(s => s.Text));
  }

  [Fact]
  public void SayAChristmasShoutAtTheTableOnlyInSeason()
  {
    var christmas = ChristmasWords.Shouts.Select(s => s.Text).ToHashSet();
    var inSeason = new List<string>();
    var outOfSeason = new List<string>();

    for (var hand = 1; hand <= 60; hand++)
    {
      inSeason.AddRange(Detect(hand, Season.Christmas).Select(r => r.Text));
      outOfSeason.AddRange(Detect(hand, Season.None).Select(r => r.Text));
    }

    inSeason.Should().Contain(w => christmas.Contains(w), "over sixty tricks the table says something Christmassy");
    outOfSeason.Should().NotContain(w => christmas.Contains(w));
  }

  [Fact]
  public void KeepTheChristmasListsShortVariedAndFamilyFriendly()
  {
    ChristmasWords.Shouts.Should().Contain(["Ho ho Hoss!", "Bah, humbug!", "Merry Christmas!"]);
    foreach (var list in ChristmasWords.All)
    {
      list.Words.Count.Should().BeInRange(4, 10);
      list.Words.Should().OnlyHaveUniqueItems();
      list.Words.Should().OnlyContain(w => w.Length <= 18, "a bubble holds a short shout");
      list.Words.Should().NotContain(w => w.Contains("god", StringComparison.OrdinalIgnoreCase)
        || w.Contains("damn", StringComparison.OrdinalIgnoreCase) || w.Contains("hell", StringComparison.OrdinalIgnoreCase));
    }

    ChristmasWords.Shouts.Should().OnlyContain(s => s.Emoji == null, "words, so they read in the display face");
  }

  /// <summary>Ana takes an ordinary trick (K♠ over Ben's Q♠) in hand <paramref name="hand"/>.</summary>
  private static IReadOnlyList<Reaction> Detect(int hand, Season season) =>
    Reactions.Detect(
      TableView.For(Playing(hand: ["10H", "KS"], current: 0, leader: 1, plays: [(1, "QS"), (2, "9S"), (3, "10S")]) with { HandNumber = hand }, 1),
      TableView.For(Playing(hand: ["10H"], current: 0, leader: 0, plays: [],
        last: new TrickView(1, [new PlayView(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("10S")), new(0, Card.Parse("KS"))], WonBy: 0))
        with { HandNumber = hand, TricksTaken = new TricksView(NorthSouth: 1, EastWest: 1) }, 1),
      season: season);
}
