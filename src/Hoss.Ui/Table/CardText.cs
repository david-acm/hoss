using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>How cards and suits read on screen and to a screen reader.</summary>
public static class CardText
{
  /// <summary>The suit glyph in text presentation (U+FE0E), so no platform turns it into an emoji.</summary>
  public static string Symbol(Suit suit) => suit switch
  {
    Suit.Spades => "♠︎",
    Suit.Hearts => "♥︎",
    Suit.Diamonds => "♦︎",
    _ => "♣︎",
  };

  public static string Rank(Rank rank) => rank switch
  {
    Domain.Rank.Nine => "9",
    Domain.Rank.Ten => "10",
    Domain.Rank.Jack => "J",
    Domain.Rank.Queen => "Q",
    Domain.Rank.King => "K",
    _ => "A",
  };

  /// <summary>"K♠", as on the PLAY button.</summary>
  public static string Short(Card card) => Rank(card.Rank) + Symbol(card.Suit);

  /// <summary>"King of spades" (in English unless words are given: "Rey de picas").</summary>
  public static string Name(Card card, Text.TableWords? words = null)
  {
    var w = words ?? Text.Words.English.Table;
    return w.CardName(w.Rank(card.Rank), card.Suit);
  }

  /// <summary>"King of ♠": the name for someone who doesn't know "K♠" yet, with the sign to find it by.</summary>
  public static string NameWithSign(Card card, Text.TableWords words) => words.CardNameWithSign(words.Rank(card.Rank), Symbol(card.Suit));

  public static bool IsRed(Suit suit) => suit is Suit.Hearts or Suit.Diamonds;

  /// <summary>"R" for the right bar, "L" for the left bar ("D" / "I" in Spanish), null otherwise (or before trump is named).</summary>
  public static string? Bar(Card card, Suit? trump, Text.TableWords? words = null)
  {
    var w = words ?? Text.Words.English.Table;
    return trump is not { } t ? null
      : Trumps.IsRightBar(card, t) ? w.RightBarMark
      : Trumps.IsLeftBar(card, t) ? w.LeftBarMark
      : null;
  }

  /// <summary>"King of spades", plus ", right bar" / ", left bar" when it is one.</summary>
  public static string Describe(Card card, Suit? trump, Text.TableWords? words = null)
  {
    var w = words ?? Text.Words.English.Table;
    var bar = trump is { } t ? (Trumps.IsRightBar(card, t) ? w.RightBar : Trumps.IsLeftBar(card, t) ? w.LeftBar : "") : "";
    return Name(card, w) + bar;
  }
}
