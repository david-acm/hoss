using System.Text.RegularExpressions;
using Hoss.Domain;

namespace Hoss.Ui.Text;

/// <summary>What a run of a lesson's line is drawn as.</summary>
public enum LessonRun
{
  /// <summary>Plain words.</summary>
  Text,

  /// <summary>Words about a red suit, in red: "hearts".</summary>
  Red,

  /// <summary>Words about the learner's team, in its colour.</summary>
  Us,

  /// <summary>Words about the other team, in its colour.</summary>
  Them,

  /// <summary>A card, named on a small one: Nine of ♣.</summary>
  Card,

  /// <summary>A suit's sign, always just before its name.</summary>
  Suit,

  /// <summary>A game word named for the first time, on a chip.</summary>
  Named,
}

/// <summary>One run of a line. <paramref name="From"/>: the words the finger starts from, underlined.</summary>
public sealed record LessonPart(LessonRun Run, string Text, Card? Card = null, bool From = false);

/// <summary>
/// The marks in the first game's words (<see cref="FirstGameWords"/>), which tie them to the table: <c>{r:hearts}</c> is red,
/// <c>{u:Ada}</c> our team's colour and <c>{t:Bix}</c> theirs, <c>{9C}</c> a small card, <c>♥</c> a suit, <c>[TRICK]</c> a new word.
/// An <c>=</c> in place of the colon, or after a card (<c>{u=Ada}</c>, <c>{9C=}</c>), is what the finger points from;
/// <c>{p=your hand}</c> is that in plain ink. Pure: Components/FirstGame/LessonWords draws the parts.
/// </summary>
public static partial class LessonText
{
  [GeneratedRegex(@"\{(?<tone>[rutp])(?<from>[:=])(?<words>[^}]+)\}|\{(?<card>(?:10|[9JQKA])[HDSC])(?<from>=)?\}|\[(?<named>[^\]]+)\]|(?<suit>[♥♦♠♣])(?<gap> )?")]
  private static partial Regex Mark();

  public static IReadOnlyList<LessonPart> Parts(string line)
  {
    var parts = new List<LessonPart>();
    var at = 0;
    foreach (Match mark in Mark().Matches(line))
    {
      if (mark.Index > at)
        parts.Add(new(LessonRun.Text, line[at..mark.Index]));
      at = mark.Index + mark.Length;
      var from = mark.Groups["from"].Value == "=";
      parts.Add(mark switch
      {
        _ when mark.Groups["tone"] is { Success: true, Value: var tone } => new(ToneOf(tone), mark.Groups["words"].Value, From: from),
        _ when mark.Groups["card"] is { Success: true, Value: var card } => new(LessonRun.Card, card, Domain.Card.Parse(card), from),
        _ when mark.Groups["named"] is { Success: true, Value: var named } => new(LessonRun.Named, named),
        _ => new(LessonRun.Suit, mark.Groups["suit"].Value),
      });
      if (mark.Groups["gap"].Success)
        parts.Add(new(LessonRun.Text, "\u00a0"));   // a suit's sign and its name stay on one row
    }
    if (at < line.Length)
      parts.Add(new(LessonRun.Text, line[at..]));
    return parts;
  }

  private static LessonRun ToneOf(string tone) => tone switch
  {
    "r" => LessonRun.Red,
    "u" => LessonRun.Us,
    "t" => LessonRun.Them,
    _ => LessonRun.Text,
  };
}
