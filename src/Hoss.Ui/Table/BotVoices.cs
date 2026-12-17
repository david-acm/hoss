using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>Which face a bot wears on its badge (the BotVoices feature flag).</summary>
public enum BotFace
{
  /// <summary>Ada: calm half-closed eyes and a small, steady smile.</summary>
  Steady,

  /// <summary>Bix: wide eyes, a big grin and a bouncy antenna.</summary>
  Bright,

  /// <summary>Cleo: one raised brow and a level mouth.</summary>
  Wry,

  /// <summary>Dot: round eyes, rosy cheeks and a warm smile.</summary>
  Warm,
}

/// <summary>A bot's personality: its face and a few lines of its own for each mood. Its strength is its level, unchanged.</summary>
public sealed record BotVoice(string Name, BotFace Face, IReadOnlyDictionary<ReactionMood, WordList> Lines)
{
  /// <summary>The bot's lines in <paramref name="language"/>: its own Spanish lines in the same moods (SpanishShouts).</summary>
  public IReadOnlyDictionary<ReactionMood, WordList> LinesIn(Text.Language language) =>
    language == Text.Language.Spanish ? SpanishShouts.VoiceOf(Name) : Lines;
}

/// <summary>
/// Ada, Bix, Cleo and Dot as characters (the BotVoices feature flag, owner decision 7: warm, no caricature): each wears its
/// own face on its badge and now and then says a line of its own in place of the table's shout. A voice is only words and
/// a face; it never changes how a bot plays. With the flag off the page never asks for one, and bots look and talk as
/// before. Lines are picked deterministically per moment, so every screen hears the same one.
/// </summary>
public static class BotVoices
{
  public static BotVoice Ada { get; } = new("Ada", BotFace.Steady, new Dictionary<ReactionMood, WordList>
  {
    [ReactionMood.Cheer] = new(ReactionMood.Cheer, ["Steady does it.", "Nicely done, us.", "Just as hoped."]),
    [ReactionMood.Groan] = new(ReactionMood.Groan, ["Next one's ours.", "Fair enough.", "Onward."]),
    [ReactionMood.Tease] = new(ReactionMood.Tease, ["Let's see it.", "Go on, then."]),
    [ReactionMood.Wow] = new(ReactionMood.Wow, ["Well, now.", "Goodness."]),
  });

  public static BotVoice Bix { get; } = new("Bix", BotFace.Bright, new Dictionary<ReactionMood, WordList>
  {
    [ReactionMood.Cheer] = new(ReactionMood.Cheer, ["Woo-hoo!", "Love it!", Shout.Say("Yes, yes!", "🙌")]),
    [ReactionMood.Groan] = new(ReactionMood.Groan, ["Aw, shucks!", "Bonk!", "Whoopsie!"]),
    [ReactionMood.Tease] = new(ReactionMood.Tease, ["Ooh, spicy!", "Bring it!"]),
    [ReactionMood.Wow] = new(ReactionMood.Wow, ["Whoa, whoa!", "No way, wow!"]),
  });

  public static BotVoice Cleo { get; } = new("Cleo", BotFace.Wry, new Dictionary<ReactionMood, WordList>
  {
    [ReactionMood.Cheer] = new(ReactionMood.Cheer, ["As planned.", "Naturally.", "Called it."]),
    [ReactionMood.Groan] = new(ReactionMood.Groan, ["Noted.", "Hm.", "Not ideal."]),
    [ReactionMood.Tease] = new(ReactionMood.Tease, ["Bold.", "Interesting."]),
    [ReactionMood.Wow] = new(ReactionMood.Wow, ["Well. Huh.", "Didn't see that."]),
  });

  public static BotVoice Dot { get; } = new("Dot", BotFace.Warm, new Dictionary<ReactionMood, WordList>
  {
    [ReactionMood.Cheer] = new(ReactionMood.Cheer, ["Oh, lovely!", "Good for us!", "Well done, all!"]),
    [ReactionMood.Groan] = new(ReactionMood.Groan, ["Oh, dear me.", "Chin up!", "Can't win 'em all."]),
    [ReactionMood.Tease] = new(ReactionMood.Tease, ["Oh, you!", "Is that so?"]),
    [ReactionMood.Wow] = new(ReactionMood.Wow, ["Well, I never!", "My, my!"]),
  });

  /// <summary>Every bot's voice, one per name of <see cref="BotRoster.Names"/>.</summary>
  public static IReadOnlyList<BotVoice> All { get; } = [Ada, Bix, Cleo, Dot];

  /// <summary>The voice of the bot in a seat; null for a person (whatever their name) or a name with no voice.</summary>
  public static BotVoice? Of(PlayerView? player) =>
    player is { Bot: not null } bot ? All.FirstOrDefault(v => string.Equals(v.Name, bot.Name, StringComparison.OrdinalIgnoreCase)) : null;

  // The moment's own slot in the seed, apart from the table's (Reactions uses 100-300 for its moments).
  private const int VoiceMoment = 400;

  /// <summary>
  /// The reaction as the bot in its seat says it: about every other time its own line for the mood (the same on every
  /// screen), else unchanged. A person's reaction, the centre's, or a void ("I don't have a ♠!") is unchanged.
  /// </summary>
  public static Reaction Speak(Reaction reaction, TableView view, int moment = 0)
  {
    if (reaction.Kind == ReactionKind.Void || reaction.Seat is not { } seat || Of(view.At(seat)) is not { } voice
        || !voice.LinesIn(view.Words.Language).TryGetValue(reaction.Mood, out var lines))
      return reaction;   // a void is a fact about the cards: a bot says it in the table's words

    var seed = Reactions.Seed(view.Game.GameId, view.Game.HandNumber, VoiceMoment + moment, seat, reaction.Kind);
    return seed % 2 == 0 ? reaction : reaction with { Shout = Reactions.Pick(lines, seed / 2) };
  }
}
