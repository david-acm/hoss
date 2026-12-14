namespace Hoss.Ui.Table;

/// <summary>One shout in a word list: what the bubble shows (<see cref="Text"/>) and what a screen reader says.</summary>
public sealed record Shout(string Words)
{
  /// <summary>What the bubble shows.</summary>
  public string Text => Words;

  /// <summary>What a screen reader says.</summary>
  public string Spoken => Words;

  public static implicit operator Shout(string words) => new(words);
}
