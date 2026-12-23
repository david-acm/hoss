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

// About one shout in seven is an emoji alone and one in four has an emoji after its words; the rest stay words, so
// the table still talks. The emoji are the owner-approved set (ReactionsShould.ApprovedEmoji): Unicode 6–11 single
// code points with emoji presentation of their own, none culturally loaded, laughing at yourself rather than at the
// other side. The classic table reactions of the picker (Jiminy Christmas!, Good night nurse!, For Pete's sake!, Bless
// your heart.) are said here too, in moments of their own mood (owner, Dec 23). A shout's sound never depends on its words (TableCues.OutcomeOf goes by its moment and mood).

public static class TrickWords
{
  public static WordList Winner { get; } = new(ReactionMood.Cheer,
    ["Aha!", "Mine!", Shout.Say("Told you so!", "😏"), "Got it!", Shout.Only("😎", "Too cool!"), Shout.Say("Gimme!", "🙌"), "Thank you!"]);

  public static WordList Loser { get; } = new(ReactionMood.Groan,
    ["No way!", Shout.Say("So close!", "😬"), "Dang it!", "Doggone it!", "Rats!", Shout.Only("🙈", "Can't look!"), Shout.Only("🤦", "Facepalm!"),
     "For Pete's sake!"]);
}

public static class TrumpedWords
{
  public static WordList Winner { get; } = new(ReactionMood.Cheer,
    [Shout.Say("Trumped!", "💥"), "Not so fast!", "Over the top!", "Snatched it!", "Gotcha!", "Sorry, not sorry!", Shout.Only("😏", "Heh!")]);

  public static WordList Victim { get; } = new(ReactionMood.Groan,
    ["Hey!", "Robbed!", "No fair!", "Seriously?", "Rude!", Shout.Say("My poor card!", "😭"), Shout.Only("😱", "Yikes!"),
     "Good night nurse!"]);
}

public static class HossWords
{
  public static WordList Opponent { get; } = new(ReactionMood.Tease,
    ["We'll see!", "Bold move!", "Big talk!", Shout.Say("Prove it!", "🤨"), "Oh really?", "Brave!", Shout.Only("👀", "Oh, we're watching!"),
     Shout.Say("Giddy up!", "🐴")]);
}

public static class DoubleHossWords
{
  public static WordList Table { get; } = new(ReactionMood.Wow,
    ["Oh, it's on!", "Double trouble!", Shout.Say("Showdown!", "🤠"), "Here we go!", "No backing down!", Shout.Only("🍿", "This'll be good!"),
     "Jiminy Christmas!"]);
}

public static class StuckDealerWords
{
  public static WordList Dealer { get; } = new(ReactionMood.Tease,
    ["Stuck with it!", Shout.Say("Fine, I'll bid!", "🙄"), "Thanks a lot…", "Here goes nothing!", "Of course…", "Gee, thanks!",
     Shout.Only("😅", "Phew, here goes!")]);
}

public static class HandMadeWords
{
  public static WordList Bidder { get; } = new(ReactionMood.Cheer,
    ["Made it!", Shout.Say("Called it!", "🎯"), "Right on!", "Nailed it!", "Easy!", "Like I said!", Shout.Only("💪", "Strong!")]);
}

public static class SetWords
{
  public static WordList Ours { get; } = new(ReactionMood.Groan,
    ["Got skunked!", "Ouch!", "Dang it!", "Doggone it!", Shout.Say("That hurts!", "🤕"), "So close!", Shout.Only("😵", "Knocked out!")]);

  /// <summary>Our team set the bidders (the owner: "We got 'em!", "We showed how it's done!"): said as a team.</summary>
  public static WordList Theirs { get; } = new(ReactionMood.Cheer,
    ["We got 'em!", "We showed 'em how!", "Set!", "Not on our watch!", Shout.Say("Teamwork!", "🙌"), "Stopped 'em cold!",
     Shout.Only("🎉", "Party time!"), "Bless your heart."]);
}

public static class CleanSweepWords
{
  public static WordList Ours { get; } = new(ReactionMood.Cheer,
    [Shout.Say("Clean sweep!", "🧹"), "All six!", "In your face!", Shout.Say("Flawless!", "✨"), "Too easy!", Shout.Only("🔥", "On fire!")]);

  public static WordList Theirs { get; } = new(ReactionMood.Wow,
    ["Clean sweep!", "Unreal!", "Wow…", "Can't stop 'em!", "All six?!", Shout.Only("🤯", "Mind blown!"), "Good night nurse!"]);
}

public static class SwingWords
{
  public static WordList Ours { get; } = new(ReactionMood.Cheer,
    ["What a swing!", "Turnaround!", Shout.Say("We're back!", "💪"), "Game on!", Shout.Only("🚀", "Lift-off!")]);

  public static WordList Theirs { get; } = new(ReactionMood.Wow,
    ["What a swing!", Shout.Say("Uh-oh…", "😬"), "Game on!", "Not for long!", Shout.Only("😮", "Whoa!"), "Jiminy Christmas!"]);
}

public static class GameOverWords
{
  public static WordList Won { get; } = new(ReactionMood.Cheer,
    ["In your face!", Shout.Say("Victory!", "🏆"), "Told you so!", "Aha!", Shout.Say("Champions!", "👑"), "Too easy!", Shout.Only("🥳", "Party!")]);

  public static WordList Lost { get; } = new(ReactionMood.Groan,
    ["Next time…", "Rematch!", "So close!", "No way!", "Doggone it!", "Dang it!", Shout.Only("😩", "Oh no!"),
     "For Pete's sake!"]);
}

/// <summary>A seat with none of the suit led says so as it trumps it: "I don't have a ♠!".</summary>
public static class VoidWords
{
  /// <summary>The words for having none of <paramref name="led"/>, its glyph drawn in the body face by the bubble.</summary>
  public static WordList For(Hoss.Domain.Suit led, Text.Language language = Text.Language.English) =>
    language == Text.Language.Spanish ? SpanishShouts.Void(led) : BySuit[led];

  private static readonly Dictionary<Hoss.Domain.Suit, WordList> BySuit = Enum.GetValues<Hoss.Domain.Suit>()
    .ToDictionary(suit => suit, suit => new WordList(ReactionMood.Tease, [$"I don't have a {CardText.Symbol(suit)}!"]));
}
