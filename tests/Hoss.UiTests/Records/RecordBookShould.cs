using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Records;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Records;

/// <summary>
/// The record kept on this device (Records): a fold over the finished games this device saw, each from the viewer's own
/// side. Ana is player 1 (seat 0, North-South) and Ben player 2 (seat 1, East-West) in every game here.
/// </summary>
public sealed class RecordBookShould
{
  private const int Ana = 1, Ben = 2;

  /// <summary>A finished game <paramref name="code"/> with these hands, won by whoever passed 31.</summary>
  private static GameResponse Finished(int code, params HandHistoryView[] hands)
  {
    var totals = hands[^1].Totals;
    return Won() with
    {
      GameId = code,
      History = hands,
      Scores = totals,
      Winner = totals.NorthSouth >= totals.EastWest ? Team.NorthSouth : Team.EastWest,
    };
  }

  /// <summary>North-South (Ana's side) win 31 to 0 in one hand of 31 points: no Hoss, no set.</summary>
  private static GameResponse UsByAMile(int code) => Finished(code, Hand(1, bidder: 2, Bid.Six, tricks: 6, points: 31, 31, 0));

  private static GameResponse ThemByAMile(int code) => Finished(code, Hand(1, bidder: 1, Bid.Six, tricks: 6, points: 31, 0, 31));

  [Fact]
  public void CountAFinishedGameAsPlayedAndWonFromTheViewersSide()
  {
    var ana = RecordBook.Empty.After(UsByAMile(10), Ana).Book;
    var ben = RecordBook.Empty.After(UsByAMile(10), Ben).Book;

    (ana.Played, ana.Won).Should().Be((1, 1));
    (ben.Played, ben.Won).Should().Be((1, 0));
  }

  [Fact]
  public void CountTheSameGameOnlyOnce()
  {
    var once = RecordBook.Empty.After(UsByAMile(10), Ana);
    var again = once.Book.After(UsByAMile(10), Ana);

    once.Counted.Should().BeTrue();
    again.Counted.Should().BeFalse();
    again.Book.Should().BeSameAs(once.Book);
    again.NewFeats.Should().BeEmpty();
  }

  [Fact]
  public void CountARematchAsAGameOfItsOwn()
  {
    var book = RecordBook.Fold([(UsByAMile(10), Ana), (UsByAMile(10), Ana), (UsByAMile(11), Ana)]);

    book.Played.Should().Be(2);
    book.Counted.Should().Equal(10, 11);
  }

  [Fact]
  public void LeaveAGameStillGoingUncounted()
  {
    var playing = UsByAMile(10) with { Stage = GameStage.Playing, Winner = null };

    RecordBook.Empty.After(playing, Ana).Should().Be(RecordUpdate.Unchanged(RecordBook.Empty));
  }

  [Fact]
  public void LeaveAGameTheViewerHasNoSeatInUncounted()
  {
    RecordBook.Empty.After(UsByAMile(10), playerId: 99).Counted.Should().BeFalse();
  }

  [Fact]
  public void CountOnlyTheViewersOwnHossesCalledAndMade()
  {
    // Ana makes a Hoss and is set on one; Ben (the other side) makes one; Ana makes a Double Hoss.
    var game = Finished(10,
      Hand(1, bidder: 0, Bid.Hoss, tricks: 6, points: 12, 12, 0),
      Hand(2, bidder: 0, Bid.Hoss, tricks: 2, points: -12, 0, 0),
      Hand(3, bidder: 1, Bid.Hoss, tricks: 6, points: 12, 0, 12),
      Hand(4, bidder: 0, Bid.DoubleHoss, tricks: 6, points: 24, 24, 12),
      Hand(5, bidder: 2, Bid.Six, tricks: 6, points: 6, 30, 12),
      Hand(6, bidder: 2, Bid.One, tricks: 1, points: 1, 31, 12));

    var book = RecordBook.Empty.After(game, Ana).Book;

    (book.HossesCalled, book.HossesMade).Should().Be((2, 1));
    (book.DoubleHossesCalled, book.DoubleHossesMade).Should().Be((1, 1));
  }

  [Fact]
  public void CountTheSetsOurSideGaveTheOtherSide()
  {
    var game = Finished(10,
      Hand(1, bidder: 1, Bid.Three, tricks: 1, points: -3, 0, -3),
      Hand(2, bidder: 3, Bid.Four, tricks: 2, points: -4, 0, -7),
      Hand(3, bidder: 0, Bid.Two, tricks: 1, points: -2, -2, -7),
      Hand(4, bidder: 0, Bid.DoubleHoss, tricks: 6, points: 24, 22, -7),
      Hand(5, bidder: 2, Bid.Six, tricks: 6, points: 6, 28, -7),
      Hand(6, bidder: 2, Bid.Three, tricks: 3, points: 3, 31, -7));

    RecordBook.Empty.After(game, Ana).Book.SetsOnThem.Should().Be(2);
    RecordBook.Empty.After(game, Ben).Book.SetsOnThem.Should().Be(1);
  }

  [Fact]
  public void KeepTheBiggestDeficitOvercomeInAWin()
  {
    // Them lead 18 to 0 after two hands: we come back and win.
    var comeback = Finished(10,
      Hand(1, bidder: 1, Bid.Six, tricks: 6, points: 6, 0, 6),
      Hand(2, bidder: 1, Bid.Hoss, tricks: 6, points: 12, 0, 18),
      Hand(3, bidder: 0, Bid.DoubleHoss, tricks: 6, points: 24, 24, 18),
      Hand(4, bidder: 2, Bid.Six, tricks: 6, points: 7, 31, 18));
    var smaller = Finished(11,
      Hand(1, bidder: 1, Bid.Five, tricks: 5, points: 5, 0, 5),
      Hand(2, bidder: 2, Bid.Six, tricks: 6, points: 31, 31, 5));

    var book = RecordBook.Fold([(comeback, Ana), (smaller, Ana)]);

    book.BestComeback.Should().Be(18);
  }

  [Fact]
  public void NotCallALossAComeback()
  {
    RecordBook.Empty.After(ThemByAMile(10), Ana).Book.BestComeback.Should().Be(0);
  }

  [Fact]
  public void KeepTheLongestRunOfWinsInTheOrderTheGamesEnded()
  {
    var book = RecordBook.Fold([
      (UsByAMile(1), Ana), (UsByAMile(2), Ana), (UsByAMile(3), Ana), (ThemByAMile(4), Ana), (UsByAMile(5), Ana),
    ]);

    (book.Streak, book.LongestStreak).Should().Be((1, 3));
  }

  [Fact]
  public void EarnTheFirstHossFeatOnceForTheViewersMadeHoss()
  {
    var hoss = Finished(10, Hand(1, bidder: 0, Bid.Hoss, tricks: 6, points: 12, 12, 0), Hand(2, bidder: 2, Bid.Six, tricks: 6, points: 19, 31, 0));
    var another = hoss with { GameId = 11 };

    var first = RecordBook.Empty.After(hoss, Ana);
    var second = first.Book.After(another, Ana);

    first.NewFeats.Should().Contain(Feat.FirstHoss);
    second.NewFeats.Should().NotContain(Feat.FirstHoss);
    second.Book.Feats.Count(f => f == Feat.FirstHoss).Should().Be(1);
    RecordBook.Empty.After(hoss, Ben).NewFeats.Should().NotContain(Feat.FirstHoss);
  }

  [Fact]
  public void NotEarnTheFirstHossFeatForAHossThatWasSet()
  {
    var set = Finished(10, Hand(1, bidder: 0, Bid.Hoss, tricks: 3, points: -12, -12, 0), Hand(2, bidder: 2, Bid.Six, tricks: 6, points: 43, 31, 0));

    RecordBook.Empty.After(set, Ana).NewFeats.Should().NotContain(Feat.FirstHoss);
  }

  [Fact]
  public void EarnTheFirstDoubleHossFeatForTheViewersMadeDoubleHoss()
  {
    var game = Finished(10, Hand(1, bidder: 0, Bid.DoubleHoss, tricks: 6, points: 24, 24, 0), Hand(2, bidder: 0, Bid.Six, tricks: 6, points: 7, 31, 0));

    RecordBook.Empty.After(game, Ana).NewFeats.Should().Contain(Feat.FirstDoubleHoss);
  }

  [Fact]
  public void EarnWonWithoutASetOnlyForAWinOurSideWasNeverSetIn()
  {
    var clean = UsByAMile(10);
    var setOnce = Finished(11, Hand(1, bidder: 2, Bid.Two, tricks: 1, points: -2, -2, 0), Hand(2, bidder: 2, Bid.Six, tricks: 6, points: 33, 31, 0));

    RecordBook.Empty.After(clean, Ana).NewFeats.Should().Contain(Feat.WonWithoutASet);
    RecordBook.Empty.After(setOnce, Ana).NewFeats.Should().NotContain(Feat.WonWithoutASet);
    RecordBook.Empty.After(ThemByAMile(12), Ana).NewFeats.Should().NotContain(Feat.WonWithoutASet);
  }

  [Theory]
  [InlineData(15, true)]
  [InlineData(14, false)]
  public void EarnTheComebackFeatFromFifteenDown(int down, bool earned)
  {
    var game = Finished(10,
      Hand(1, bidder: 1, Bid.Six, tricks: 6, points: down, 0, down),
      Hand(2, bidder: 2, Bid.Six, tricks: 6, points: 31, 31, down));

    RecordBook.Empty.After(game, Ana).NewFeats.Contains(Feat.ComebackFrom15).Should().Be(earned);
  }

  [Fact]
  public void NameANewBestComebackOnlyWhenItBeatsTheOldOne()
  {
    GameResponse Down(int code, int down) => Finished(code,
      Hand(1, bidder: 1, Bid.Six, tricks: 6, points: down, 0, down),
      Hand(2, bidder: 2, Bid.Six, tricks: 6, points: 31, 31, down));

    var first = RecordBook.Empty.After(Down(1, 8), Ana);
    var smaller = first.Book.After(Down(2, 5), Ana);
    var bigger = smaller.Book.After(Down(3, 12), Ana);

    first.NewBests.Should().Contain(NewBest.Comeback);
    smaller.NewBests.Should().NotContain(NewBest.Comeback);
    bigger.NewBests.Should().Contain(NewBest.Comeback);
    bigger.Book.BestComeback.Should().Be(12);
  }

  [Fact]
  public void NameANewBestStreakFromTwoWinsInARow()
  {
    var one = RecordBook.Empty.After(UsByAMile(1), Ana);
    var two = one.Book.After(UsByAMile(2), Ana);

    one.NewBests.Should().NotContain(NewBest.Streak);
    two.NewBests.Should().Contain(NewBest.Streak);
  }

  [Fact]
  public void WordEachBestAndFeatForTheScreen()
  {
    var book = RecordBook.Empty with { BestComeback = 18, LongestStreak = 3 };

    book.Words(NewBest.Comeback).Should().Be("Comeback from 18 down");
    book.Words(NewBest.Streak).Should().Be("3 wins in a row");
    Enum.GetValues<Feat>().Select(RecordBook.Name).Should().Equal("First Hoss", "First Double Hoss", "Won without a set", "Comeback from 15 down");
  }

  [Fact]
  public void RoundTripThroughJson()
  {
    var book = RecordBook.Fold([(UsByAMile(1), Ana), (ThemByAMile(2), Ana)]);

    var json = System.Text.Json.JsonSerializer.Serialize(book, System.Text.Json.JsonSerializerOptions.Web);
    var back = System.Text.Json.JsonSerializer.Deserialize<RecordBook>(json, System.Text.Json.JsonSerializerOptions.Web)!;

    back.Should().BeEquivalentTo(book);
    json.Should().Contain("\"WonWithoutASet\"");
  }
}
