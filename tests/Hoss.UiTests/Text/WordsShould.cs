using System.Collections;
using System.Reflection;
using Hoss.Domain;
using Hoss.Ui.Text;

namespace Hoss.UiTests.Text;

/// <summary>
/// The words of each language (Text/Words). The compiler already refuses a language that leaves a member out (every
/// member is <c>required</c>); these guards catch what it can't: an empty line, a template that answers nothing, and an
/// English line pasted into Spanish untranslated.
/// </summary>
public sealed class WordsShould
{
  public static TheoryData<string> Languages => new() { "en", "es" };

  /// <summary>Every line of a language, by its path ("Lobby.Title"), templates filled with sample values.</summary>
  private static IEnumerable<(string Path, string Text)> Lines(object words, string path = "")
  {
    var members = words.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
      .Where(p => p.GetIndexParameters().Length == 0 && p.Name != "EqualityContract");
    foreach (var property in members)
    {
      var at = path.Length == 0 ? property.Name : $"{path}.{property.Name}";
      var value = property.GetValue(words);
      switch (value)
      {
        case null:
          yield return (at, "");
          break;
        case string text:
          yield return (at, text);
          break;
        case Delegate template:
          foreach (var sample in Samples(template.Method.GetParameters()))
            yield return ($"{at}({string.Join(", ", sample)})", template.DynamicInvoke(sample) as string ?? "");
          break;
        case Language or System.Globalization.CultureInfo:
          break;
        case IReadOnlyList<Func<string, string>> templates:   // the greetings: one line per place, so both languages have as many
          for (var i = 0; i < templates.Count; i++)
            foreach (var sample in SamplesOf(typeof(string)))
              yield return ($"{at}[{i}]({sample})", templates[i]((string)sample!));
          break;
        case IReadOnlyList<string> lines:
          for (var i = 0; i < lines.Count; i++)
            yield return ($"{at}[{i}]", lines[i]);
          break;
        case IEnumerable:
          throw new InvalidOperationException($"{at}: a list of words needs its own guard.");
        default:
          foreach (var line in Lines(value, at))
            yield return line;
          break;
      }
    }
  }

  /// <summary>Sample arguments for a template: a long name, small and large numbers, every value of an enum, both of a bool.</summary>
  private static IEnumerable<object?[]> Samples(ParameterInfo[] parameters)
  {
    IEnumerable<object?[]> all = [[]];
    foreach (var values in parameters.Select(p => SamplesOf(p.ParameterType)))
      all = all.SelectMany(a => values.Select(v => a.Append(v).ToArray()));
    return all;
  }

  /// <summary>The sample values of one parameter's type.</summary>
  private static object?[] SamplesOf(Type type) => type switch
  {
    var t when t == typeof(string) => ["Maximiliana Fernández", "Al"],
    var t when t == typeof(int) => [0, 1, 4, 9999],
    var t when t == typeof(bool) => [true, false],
    var t when t.IsEnum => Enum.GetValues(t).Cast<object?>().ToArray(),
    var t => throw new InvalidOperationException($"No sample for a {t.Name}."),
  };

  [Theory]
  [MemberData(nameof(Languages))]
  public void FillEveryLineInEveryLanguage(string tag)
  {
    var lines = Lines(Words.For(LanguageChoice.FromTag(tag)!.Value)).ToList();

    lines.Should().NotBeEmpty();
    lines.Where(l => string.IsNullOrWhiteSpace(l.Text)).Select(l => l.Path).Should().BeEmpty("every line has words");
  }

  [Fact]
  public void SayEachLanguageInItsOwnTag()
  {
    Words.English.Tag.Should().Be("en");
    Words.Spanish.Tag.Should().Be("es");
    Words.For(Language.English).Should().BeSameAs(Words.English);
    Words.For(Language.Spanish).Should().BeSameAs(Words.Spanish);
  }

  // Lines that are the same in both languages on purpose: names, codes, a word Spanish borrows.
  private static readonly HashSet<string> SameInBoth =
  [
    "Landing.TablesFullOk",   // OK
    "Feedback.Category(Idea)",
    "Support.Pizza",
    "Table.PairingVs",
    // Hoss is a name and trump is kept in English (docs/spanish-glossary.md); a Hoss bid's tag is the bid alone.
    "Table.Bid(Hoss)", "Table.BidCard(Hoss)", "Table.Trump", "Table.IsTrump", "FirstGame.Timeline.Phases[2]",
    "FirstGame.Learned[1]", "FirstGame.Learned[4]", "FirstGame.Learned[5]",   // Trump, Bars, Hoss
    "Table.BidRowTag(Maximiliana Fernández, True)", "Table.BidRowTag(Al, True)",
    "Table.WonTheBid(Maximiliana Fernández, Maximiliana Fernández, True)", "Table.WonTheBid(Maximiliana Fernández, Al, True)",
    "Table.WonTheBid(Al, Maximiliana Fernández, True)", "Table.WonTheBid(Al, Al, True)",
  ];

  [Fact]
  public void TranslateEveryLineIntoSpanish()
  {
    var english = Lines(Words.English).ToDictionary(l => l.Path, l => l.Text);
    var spanish = Lines(Words.Spanish).ToDictionary(l => l.Path, l => l.Text);

    spanish.Keys.Should().BeEquivalentTo(english.Keys);
    // A line with no letters (a bid's number) reads the same in every language.
    spanish.Where(l => l.Value == english[l.Key] && !SameInBoth.Contains(l.Key) && l.Value.Any(char.IsLetter)).Select(l => l.Key).Should()
      .BeEmpty("a Spanish line identical to the English one was most likely pasted and not translated");
  }

  [Theory]
  [InlineData(BotLevel.Easy, "EASY", "FÁCIL")]
  [InlineData(BotLevel.Medium, "MEDIUM", "MEDIO")]
  [InlineData(BotLevel.Hard, "HARD", "DIFÍCIL")]
  public void NameEachBotLevel(BotLevel level, string english, string spanish)
  {
    Words.English.Bots.Level(level).Should().Be(english);
    Words.Spanish.Bots.Level(level).Should().Be(spanish);
  }
}
