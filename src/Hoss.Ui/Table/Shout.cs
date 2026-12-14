namespace Hoss.Ui.Table;

/// <summary>One shout in a word list: what the bubble shows (<see cref="Text"/>) and what a screen reader says.</summary>
public sealed record Shout(string Words)
{
  /// <summary>What the bubble shows.</summary>
  public string Text => Words;

  /// <summary>What a screen reader says.</summary>
  public string Spoken => Words;

  /// <summary>The emoji after the words, or the whole shout when it has no words.</summary>
  public string? Emoji => throw new NotImplementedException();

  /// <summary>An emoji with no words: drawn big, read out as its label.</summary>
  public bool Alone => throw new NotImplementedException();

  /// <summary>Words with an emoji after them ("Told you so! 😏"); a screen reader says the words.</summary>
  public static Shout Say(string words, string emoji) => throw new NotImplementedException();

  /// <summary>An emoji alone ("😎"), with the words a screen reader says for it ("Too cool!").</summary>
  public static Shout Only(string emoji, string spoken) => throw new NotImplementedException();

  public static implicit operator Shout(string words) => new(words);
}
