namespace Hoss.Ui.Table;

/// <summary>The words for one moment, all said in one mood.</summary>
public sealed record WordList(ReactionMood Mood, IReadOnlyList<string> Words);

/// <summary>Every word list, for the checks that keep them short and varied.</summary>
public static class ReactionWords
{
  public static IReadOnlyList<WordList> All =>
  [
    TrickWords.Winner, TrickWords.Loser, TrumpedWords.Winner, TrumpedWords.Victim, HossWords.Opponent,
    DoubleHossWords.Table, StuckDealerWords.Dealer, HandMadeWords.Bidder, SetWords.Ours, SetWords.Theirs,
    CleanSweepWords.Ours, CleanSweepWords.Theirs, SwingWords.Ours, SwingWords.Theirs, GameOverWords.Won,
    GameOverWords.Lost,
  ];
}

public static class TrickWords
{
  public static WordList Winner { get; } = new(ReactionMood.Cheer, []);
  public static WordList Loser { get; } = new(ReactionMood.Groan, []);
}

public static class TrumpedWords
{
  public static WordList Winner { get; } = new(ReactionMood.Cheer, []);
  public static WordList Victim { get; } = new(ReactionMood.Groan, []);
}

public static class HossWords
{
  public static WordList Opponent { get; } = new(ReactionMood.Tease, []);
}

public static class DoubleHossWords
{
  public static WordList Table { get; } = new(ReactionMood.Wow, []);
}

public static class StuckDealerWords
{
  public static WordList Dealer { get; } = new(ReactionMood.Tease, []);
}

public static class HandMadeWords
{
  public static WordList Bidder { get; } = new(ReactionMood.Cheer, []);
}

public static class SetWords
{
  public static WordList Ours { get; } = new(ReactionMood.Groan, []);
  public static WordList Theirs { get; } = new(ReactionMood.Cheer, []);
}

public static class CleanSweepWords
{
  public static WordList Ours { get; } = new(ReactionMood.Cheer, []);
  public static WordList Theirs { get; } = new(ReactionMood.Wow, []);
}

public static class SwingWords
{
  public static WordList Ours { get; } = new(ReactionMood.Cheer, []);
  public static WordList Theirs { get; } = new(ReactionMood.Wow, []);
}

public static class GameOverWords
{
  public static WordList Won { get; } = new(ReactionMood.Cheer, []);
  public static WordList Lost { get; } = new(ReactionMood.Groan, []);
}
