using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// The card this player has chosen for the trick, on their turn or before it (<see cref="TableView.MayChooseEarly"/>). A
/// choice stays on this screen: neither the server's game nor the table hears of it until the page plays the card. It keeps
/// no clock: the page says what time it is.
/// </summary>
public sealed class CardChoice
{
  /// <summary>
  /// A second tap on a chosen card lets it go while you wait and plays it on your turn, so one made just before your turn, and
  /// read just after it, would play a card its player meant to put back. For this long after the turn arrives such a tap does
  /// neither: the choice stays and the card says "Tap again", so what happens next is asked for. PLAY, off until your turn,
  /// plays at once.
  /// </summary>
  public static readonly TimeSpan TurnSettles = TimeSpan.FromMilliseconds(500);

  private Card? _card;
  private bool _early;
  private DateTimeOffset _turnAt;

  /// <summary>The last tap on the chosen card came too early in the turn to play it: the card asks for another.</summary>
  public bool TapAgain { get; private set; }

  /// <summary>The card chosen, while it is still one the player may play now or, before their turn, choose for it.</summary>
  public Card? CardIn(TableView view) => _card is { } card && view.Choosable.Contains(card) ? card : null;

  /// <summary>The card PLAY sends: the one chosen, once it is the player's turn; null until then.</summary>
  public Card? ToPlay(TableView view) => view.IsMyTurn ? CardIn(view) : null;

  /// <summary>The player taps another card, or lets theirs go (null).</summary>
  public void Choose(TableView? view, Card? card)
  {
    _card = card;
    _early = card is not null && view is { MayChooseEarly: true };
    TapAgain = false;
  }

  /// <summary>
  /// The table changed: a choice the suit led rules out, or whose hand is over, is dropped for good, never put back later.
  /// <paramref name="before"/> is the view it follows, or null when the table has just
  /// opened, or shows another game or seat; a null <paramref name="view"/> is a table that has gone.
  /// </summary>
  public void Follow(TableView? before, TableView? view, DateTimeOffset now)
  {
    if (before is not { IsMyTurn: true } && view is { IsMyTurn: true })
      _turnAt = now;
    if (view is null || CardIn(view) is null || before?.Game.HandNumber != view.Game.HandNumber)
      LetGo();
  }

  /// <summary>
  /// The chosen card was tapped again on your turn: true when that plays it. False when it came too early in the turn, and the
  /// card then asks for another tap (<see cref="TapAgain"/>).
  /// </summary>
  public bool TapPlays(DateTimeOffset now)
  {
    TapAgain = _early && now - _turnAt < TurnSettles;
    return !TapAgain;
  }

  /// <summary>Nothing is chosen any more: the card was sent, or the choice no longer holds.</summary>
  public void LetGo() => (_card, _early, TapAgain) = (null, false, false);
}
