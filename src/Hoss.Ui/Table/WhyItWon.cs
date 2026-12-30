using Hoss.Domain;
using Hoss.Ui.Text;

namespace Hoss.Ui.Table;

/// <summary>What made a card win its trick.</summary>
public enum WinReason
{
  /// <summary>The highest card of the suit led; nobody played trump.</summary>
  HighestOfSuit,

  /// <summary>Nobody else had the suit led, and nobody played trump.</summary>
  OnlyOneOfSuit,

  /// <summary>The one trump on a trick led in another suit.</summary>
  TrumpBeats,

  /// <summary>The highest of the trumps played.</summary>
  HighestTrump,

  /// <summary>The jack of trump: nothing beats it.</summary>
  RightBar,

  /// <summary>The other jack of trump's colour, which counts as trump.</summary>
  LeftBar,
}

/// <summary>
/// Why a card won its trick, for someone learning: a tap on a winning marble (Components/FirstGame/GameTimeline) and Guided
/// mode's hint about the trick just taken (the <c>TrickHint</c> flag) say the same. Who won comes from the server or the
/// lesson's script, never from here; this only words it (docs/decisions/0010-server-sends-results.md).
/// </summary>
public static class WhyItWon
{
  /// <summary>What made <paramref name="winner"/> win, the server's or the script's winner of these cards.</summary>
  /// <param name="cards">The trick in the order it was played.</param>
  public static WinReason Of(IReadOnlyList<Card> cards, Card winner, Suit trump)
  {
    if (Trumps.IsRightBar(winner, trump))
      return WinReason.RightBar;
    if (Trumps.IsLeftBar(winner, trump))
      return WinReason.LeftBar;
    var led = Trumps.EffectiveSuit(cards[0], trump);
    var others = cards.Where(c => c != winner).ToList();
    if (Trumps.IsTrump(winner, trump))
      return led == trump || others.Any(c => Trumps.IsTrump(c, trump)) ? WinReason.HighestTrump : WinReason.TrumpBeats;
    return others.Any(c => Trumps.EffectiveSuit(c, trump) == led) ? WinReason.HighestOfSuit : WinReason.OnlyOneOfSuit;
  }

  /// <summary>The reason in words. <paramref name="card"/> and <paramref name="suit"/> say how the caller writes a card and a suit.</summary>
  public static string Say(IReadOnlyList<Card> cards, Card winner, Suit trump, TableWords words, Func<Card, string> card, Func<Suit, string> suit) =>
    Of(cards, winner, trump) switch
    {
      WinReason.HighestOfSuit => words.WonAsHighest(card(winner), suit(winner.Suit)),
      WinReason.OnlyOneOfSuit => words.WonAlone(card(winner), suit(winner.Suit)),
      WinReason.TrumpBeats => words.WonAsTrump(card(winner), suit(Trumps.EffectiveSuit(cards[0], trump))),
      WinReason.HighestTrump => words.WonAsHighestTrump(card(winner)),
      WinReason.RightBar => words.WonAsRightBar(card(winner)),
      _ => words.WonAsLeftBar(card(winner), card(new Card(Rank.Jack, trump))),
    };
}
