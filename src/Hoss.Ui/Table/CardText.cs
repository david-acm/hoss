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

  /// <summary>"King of spades".</summary>
  public static string Name(Card card) => $"{card.Rank switch
  {
    Domain.Rank.Nine => "Nine",
    Domain.Rank.Ten => "Ten",
    _ => card.Rank.ToString(),
  }} of {card.Suit.ToString().ToLowerInvariant()}";

  public static bool IsRed(Suit suit) => suit is Suit.Hearts or Suit.Diamonds;

  /// <summary>"R" for the right bar, "L" for the left bar, null otherwise (or before trump is named).</summary>
  public static string? Bar(Card card, Suit? trump) => trump is not { } t ? null
    : Trumps.IsRightBar(card, t) ? "R"
    : Trumps.IsLeftBar(card, t) ? "L"
    : null;

  /// <summary>"King of spades", plus ", right bar" / ", left bar" when it is one.</summary>
  public static string Describe(Card card, Suit? trump) => Name(card) + Bar(card, trump) switch
  {
    "R" => ", right bar",
    "L" => ", left bar",
    _ => "",
  };
}
