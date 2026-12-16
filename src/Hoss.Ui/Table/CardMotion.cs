using System.Globalization;
using Hoss.Domain;
using Hoss.Ui.Theme;

namespace Hoss.Ui.Table;

/// <summary>
/// The card-motion timings of a theme, read from its <c>Motion*</c> tokens ("420ms"), for what the
/// components must time themselves: when a card waits its turn to fly, when a taken trick is gathered,
/// and when the hand summary opens after the last trick. The animations themselves are CSS on the same tokens.
/// </summary>
public sealed record CardMotion(TimeSpan Play, TimeSpan Stagger, TimeSpan Hold, TimeSpan Collect, TimeSpan Slam = default)
{
  public static bool Slams(Card? card, Suit? trump) => throw new NotImplementedException();

  /// <summary>From a card landing to its trick gone: hold, then gather to the winner.</summary>
  public TimeSpan TakenTrick => Play + Hold + Collect;

  /// <summary>From bidding ending to the bids gone to the winner: the last bid lands (if it just came), held, gathered.</summary>
  public TimeSpan BidsGathered(bool landing) => (landing ? Play : TimeSpan.Zero) + Hold + Collect;

  public static CardMotion For(HossPalette palette) => new(
    Ms(palette.MotionCardPlay), Ms(palette.MotionCardStagger), Ms(palette.MotionTrickHold), Ms(palette.MotionTrickCollect));

  /// <summary>A motion token ("420ms") as a duration.</summary>
  public static TimeSpan Ms(string token) => token.EndsWith("ms", StringComparison.Ordinal)
    ? TimeSpan.FromMilliseconds(double.Parse(token[..^2], CultureInfo.InvariantCulture))
    : throw new FormatException($"A motion duration is written in ms: '{token}'.");
}
