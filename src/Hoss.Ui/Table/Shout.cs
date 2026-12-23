namespace Hoss.Ui.Table;

/// <summary>
/// One shout in a word list: words, words with an emoji after them ("Told you so! 😏"), or an emoji alone ("😎") with
/// the words a screen reader says for it ("Too cool!"). An emoji alone can't be made without its spoken label.
/// </summary>
public sealed record Shout
{
  private Shout(string words, string? emoji, string spoken) => (Words, Emoji, Spoken) = (words, emoji, spoken);

  /// <summary>The words ("" for an emoji alone).</summary>
  public string Words { get; }

  /// <summary>The emoji after the words, or the whole shout when it has no words.</summary>
  public string? Emoji { get; }

  /// <summary>What a screen reader says: the words, or an emoji alone's label (never the emoji's own name).</summary>
  public string Spoken { get; }

  /// <summary>An emoji with no words: drawn big, read out as its label.</summary>
  public bool Alone => Emoji is not null && Words.Length == 0;

  /// <summary>The language of the words when it isn't the page's (BCP 47, "en"); null for the page's own.</summary>
  public string? Lang { get; init; }

  /// <summary>What the bubble shows.</summary>
  public string Text => Emoji is null ? Words : Alone ? Emoji : $"{Words} {Emoji}";

  /// <summary>Words with an emoji after them ("Told you so! 😏"); a screen reader says the words.</summary>
  public static Shout Say(string words, string emoji) => new(words, emoji, words);

  /// <summary>An emoji alone ("😎"), with the words a screen reader says for it ("Too cool!").</summary>
  public static Shout Only(string emoji, string spoken) => new("", emoji, spoken);

  public static implicit operator Shout(string words) => new(words, null, words);
}
