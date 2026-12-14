namespace Hoss.Ui.Table;

/// <summary>The words for one moment, all said in one mood. Family-friendly, short enough for a bubble.</summary>
public sealed record WordList(ReactionMood Mood, IReadOnlyList<Shout> Shouts)
{
  /// <summary>Each shout as the bubble shows it.</summary>
  public IReadOnlyList<string> Words { get; } = [.. Shouts.Select(s => s.Text)];
}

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
  public static WordList Winner { get; } = new(ReactionMood.Cheer, ["Aha!", "Mine!", "Told you so!", "Got it!", "Gimme!", "Thank you!"]);
  public static WordList Loser { get; } = new(ReactionMood.Groan, ["No way!", "So close!", "Dang it!", "Doggone it!", "Rats!", "Hmph!"]);
}

public static class TrumpedWords
{
  public static WordList Winner { get; } = new(ReactionMood.Cheer, ["Trumped!", "Not so fast!", "Over the top!", "Snatched it!", "Gotcha!", "Sorry, not sorry!"]);
  public static WordList Victim { get; } = new(ReactionMood.Groan, ["Hey!", "Robbed!", "No fair!", "Seriously?", "Rude!", "My poor card!"]);
}

public static class HossWords
{
  public static WordList Opponent { get; } = new(ReactionMood.Tease, ["We'll see!", "Bold move!", "Big talk!", "Prove it!", "Oh really?", "Brave!"]);
}

public static class DoubleHossWords
{
  public static WordList Table { get; } = new(ReactionMood.Wow, ["Oh, it's on!", "Double trouble!", "Showdown!", "Here we go!", "No backing down!"]);
}

public static class StuckDealerWords
{
  public static WordList Dealer { get; } = new(ReactionMood.Tease, ["Stuck with it!", "Fine, I'll bid!", "Thanks a lot…", "Here goes nothing!", "Of course…", "Gee, thanks!"]);
}

public static class HandMadeWords
{
  public static WordList Bidder { get; } = new(ReactionMood.Cheer, ["Made it!", "Called it!", "Right on!", "Nailed it!", "Easy!", "Like I said!"]);
}

public static class SetWords
{
  public static WordList Ours { get; } = new(ReactionMood.Groan, ["Got skunked!", "Ouch!", "Dang it!", "Doggone it!", "That hurts!", "So close!"]);
  public static WordList Theirs { get; } = new(ReactionMood.Cheer, ["Set!", "Gotcha!", "Got 'em!", "Skunked!", "Down they go!", "Ha!"]);
}

public static class CleanSweepWords
{
  public static WordList Ours { get; } = new(ReactionMood.Cheer, ["Clean sweep!", "All six!", "In your face!", "Flawless!", "Too easy!"]);
  public static WordList Theirs { get; } = new(ReactionMood.Wow, ["Clean sweep!", "Unreal!", "Wow…", "Can't stop 'em!", "All six?!"]);
}

public static class SwingWords
{
  public static WordList Ours { get; } = new(ReactionMood.Cheer, ["What a swing!", "Turnaround!", "We're back!", "Game on!"]);
  public static WordList Theirs { get; } = new(ReactionMood.Wow, ["What a swing!", "Uh-oh…", "Game on!", "Not for long!"]);
}

public static class GameOverWords
{
  public static WordList Won { get; } = new(ReactionMood.Cheer, ["In your face!", "Victory!", "Told you so!", "Aha!", "Champions!", "Too easy!"]);
  public static WordList Lost { get; } = new(ReactionMood.Groan, ["Next time…", "Rematch!", "So close!", "No way!", "Doggone it!", "Dang it!"]);
}
