using Hoss.Ui.Text;

namespace Hoss.Ui;

/// <summary>The part of the day a greeting can speak to, from this device's local time.</summary>
public enum DayPart
{
  /// <summary>5:00 to 11:59.</summary>
  Morning,

  /// <summary>12:00 to 17:59.</summary>
  Afternoon,

  /// <summary>18:00 to 21:59.</summary>
  Evening,

  /// <summary>22:00 to 4:59.</summary>
  Night,
}

/// <summary>
/// Which greeting the landing page says to a player whose name this device remembers (owner): a line for the part of
/// the day or one for any time, picked once per page. Kept as the part and the line's place, so the page says the same
/// line in whichever language it is drawn.
/// </summary>
public sealed record Greeting(DayPart Part, int Index)
{
  /// <summary>The line, in <paramref name="words"/>, for <paramref name="name"/>.</summary>
  public GreetingLine For(GreetingWords words, string name)
  {
    var lines = words.At(Part);
    return GreetingLine.Of(lines[Index % lines.Count], name);
  }
}

/// <summary>
/// A greeting in its pieces, so the page can move the name by itself (a name just submitted slides from the field into the
/// line): the words before the name, the name, and the mark after it.
/// </summary>
public sealed record GreetingLine(string Before, string Name, string After)
{
  /// <summary><paramref name="line"/> said to <paramref name="name"/>. Every line ends in the name (GreetingShould).</summary>
  public static GreetingLine Of(Func<string, string> line, string name)
  {
    const string Place = "\n";   // no line has a line break of its own, so it marks the name's place
    var said = line(Place);
    var at = said.IndexOf(Place, StringComparison.Ordinal);
    return new(said[..at].TrimEnd(), name, said[(at + Place.Length)..]);
  }
}

/// <summary>
/// Picks the landing page's greeting: the part of the day from the injected <see cref="TimeProvider"/>'s local time, and
/// a line among that part's and the any-time ones through <c>pick</c> (given a count, a place below it: the process's
/// random numbers, or a test's fixed choice).
/// </summary>
public sealed class Greeter(TimeProvider clock, Func<int, int> pick)
{
  /// <summary>A greeter that picks at random.</summary>
  public Greeter(TimeProvider clock) : this(clock, Random.Shared.Next) { }

  /// <summary>The part of the day an hour (0 to 23) falls in.</summary>
  public static DayPart PartOf(int hour) => hour switch
  {
    >= 5 and < 12 => DayPart.Morning,
    >= 12 and < 18 => DayPart.Afternoon,
    >= 18 and < 22 => DayPart.Evening,
    _ => DayPart.Night,
  };

  /// <summary>A greeting for now.</summary>
  public Greeting Pick(GreetingWords words)
  {
    var part = PartOf(clock.GetLocalNow().Hour);
    return new(part, pick(words.At(part).Count));
  }
}
