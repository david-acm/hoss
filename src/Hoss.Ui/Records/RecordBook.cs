using System.Text.Json.Serialization;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Records;

/// <summary>A small feat, earned once on this device and kept on the record card.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Feat>))]
public enum Feat
{
  /// <summary>You went Hoss and took all six.</summary>
  FirstHoss,

  /// <summary>You called a Double Hoss and took all six.</summary>
  FirstDoubleHoss,

  /// <summary>Your side won a game without being set once.</summary>
  WonWithoutASet,

  /// <summary>Your side won a game it trailed by 15 or more.</summary>
  ComebackFrom15,
}

/// <summary>A best this game set, for the game-won screen's NEW BEST line.</summary>
public enum NewBest
{
  Comeback,
  Streak,
}

/// <summary>
/// One player's record on this device (Records, owner decision 6): folded from the finished games this device saw, as
/// that player's own view showed them (<see cref="GameResponse.History"/>, <see cref="GameResponse.Winner"/>). Nothing in
/// it comes from or goes to the server. Each game counts once, by its code (<see cref="Counted"/>), so a reload, a second
/// look or a rematch never counts a game twice.
/// </summary>
public sealed record RecordBook
{
  public static RecordBook Empty { get; } = new();

  /// <summary>The comeback a <see cref="Feat.ComebackFrom15"/> needs: the most your side trailed by in a game it won.</summary>
  public const int BigComeback = 15;

  public int Played { get; init; }

  public int Won { get; init; }

  /// <summary>Hosses you called (you went alone for all six).</summary>
  public int HossesCalled { get; init; }

  public int HossesMade { get; init; }

  public int DoubleHossesCalled { get; init; }

  public int DoubleHossesMade { get; init; }

  /// <summary>Hands where your side set the other side's bid.</summary>
  public int SetsOnThem { get; init; }

  /// <summary>The most your side trailed by in a game it went on to win (0: never behind in a win).</summary>
  public int BestComeback { get; init; }

  /// <summary>Wins in a row right now, in the order this device saw the games end.</summary>
  public int Streak { get; init; }

  public int LongestStreak { get; init; }

  /// <summary>The feats earned, in the order they were earned.</summary>
  public IReadOnlyList<Feat> Feats { get; init; } = [];

  /// <summary>The codes of the games already counted.</summary>
  public IReadOnlyList<int> Counted { get; init; } = [];

  /// <summary>Every finished game in <paramref name="games"/> (seen by <c>PlayerId</c>), in order, from an empty record.</summary>
  public static RecordBook Fold(IEnumerable<(GameResponse Game, int PlayerId)> games) =>
    games.Aggregate(Empty, (book, seen) => book.After(seen.Game, seen.PlayerId).Book);

  /// <summary>
  /// The record once <paramref name="game"/> is counted, as seat <paramref name="playerId"/> saw it. A game that is not
  /// over, that this player has no seat in, or that is already counted changes nothing.
  /// </summary>
  public RecordUpdate After(GameResponse game, int playerId)
  {
    if (game is not { Stage: Hoss.Domain.GameStage.Finished, Winner: { } winner } || Counted.Contains(game.GameId)
        || game.Players.FirstOrDefault(p => p.PlayerId == playerId) is not { } me)
      return RecordUpdate.Unchanged(this);

    var us = me.Team;
    var won = winner == us;
    int hossesCalled = 0, hossesMade = 0, doublesCalled = 0, doublesMade = 0, setsOnThem = 0, deficit = 0;
    var weWereSet = false;
    foreach (var hand in game.History)
    {
      var points = hand.BiddingTeam == Hoss.Domain.Team.NorthSouth ? hand.NorthSouthPoints : hand.EastWestPoints;
      if (hand.Bidder == me.Seat && hand.Bid == Hoss.Domain.Bid.Hoss)
        (hossesCalled, hossesMade) = (hossesCalled + 1, hossesMade + (points > 0 ? 1 : 0));
      if (hand.Bidder == me.Seat && hand.Bid == Hoss.Domain.Bid.DoubleHoss)
        (doublesCalled, doublesMade) = (doublesCalled + 1, doublesMade + (points > 0 ? 1 : 0));
      if (points < 0 && hand.BiddingTeam != us)
        setsOnThem++;
      if (points < 0 && hand.BiddingTeam == us)
        weWereSet = true;
      var (ours, theirs) = us == Hoss.Domain.Team.NorthSouth
        ? (hand.Totals.NorthSouth, hand.Totals.EastWest)
        : (hand.Totals.EastWest, hand.Totals.NorthSouth);
      deficit = Math.Max(deficit, theirs - ours);
    }

    var comeback = won ? deficit : 0;
    var streak = won ? Streak + 1 : 0;
    var book = this with
    {
      Played = Played + 1,
      Won = Won + (won ? 1 : 0),
      HossesCalled = HossesCalled + hossesCalled,
      HossesMade = HossesMade + hossesMade,
      DoubleHossesCalled = DoubleHossesCalled + doublesCalled,
      DoubleHossesMade = DoubleHossesMade + doublesMade,
      SetsOnThem = SetsOnThem + setsOnThem,
      BestComeback = Math.Max(BestComeback, comeback),
      Streak = streak,
      LongestStreak = Math.Max(LongestStreak, streak),
      Counted = [.. Counted, game.GameId],
    };

    var earned = new List<Feat>();
    if (hossesMade > 0)
      earned.Add(Feat.FirstHoss);
    if (doublesMade > 0)
      earned.Add(Feat.FirstDoubleHoss);
    if (won && !weWereSet)
      earned.Add(Feat.WonWithoutASet);
    if (won && comeback >= BigComeback)
      earned.Add(Feat.ComebackFrom15);
    var newFeats = earned.Where(f => !Feats.Contains(f)).ToList();

    var newBests = new List<NewBest>();
    if (book.BestComeback > BestComeback)
      newBests.Add(NewBest.Comeback);
    if (book.LongestStreak > LongestStreak && book.LongestStreak >= 2)
      newBests.Add(NewBest.Streak);

    return new RecordUpdate(book with { Feats = [.. Feats, .. newFeats] }, true, newFeats, newBests);
  }

  /// <summary>"Comeback from 18 down", "3 wins in a row": a best in the game-won screen's words.</summary>
  public string Words(NewBest best) => best switch
  {
    NewBest.Comeback => $"Comeback from {BestComeback} down",
    _ => $"{LongestStreak} wins in a row",
  };

  /// <summary>A feat's name on the toast and the card.</summary>
  public static string Name(Feat feat) => feat switch
  {
    Feat.FirstHoss => "First Hoss",
    Feat.FirstDoubleHoss => "First Double Hoss",
    Feat.WonWithoutASet => "Won without a set",
    _ => $"Comeback from {BigComeback} down",
  };
}

/// <summary>The record after one game, with what that game earned: new feats and new bests (both empty when none).</summary>
public sealed record RecordUpdate(RecordBook Book, bool Counted, IReadOnlyList<Feat> NewFeats, IReadOnlyList<NewBest> NewBests)
{
  public static RecordUpdate Unchanged(RecordBook book) => new(book, false, [], []);
}
