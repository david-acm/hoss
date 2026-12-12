using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

public enum SeatPosition
{
  Bottom,
  Left,
  Top,
  Right,
}

public sealed record TrickSlot(SeatPosition Position, int Seat, string Label, Card? Card, string? Tag = null, bool Placeholder = false);

public sealed record BidLine(string Name, string Bid, bool High);

public sealed class TableView
{
  public const int TricksPerHand = 6;

  public static TableView For(GameResponse game, int? playerId) => throw new NotImplementedException();

  public GameResponse Game => throw new NotImplementedException();
  public PlayerView? Me => throw new NotImplementedException();
  public int MySeat => throw new NotImplementedException();
  public Team Us => throw new NotImplementedException();
  public Team Them => throw new NotImplementedException();
  public GameStage Stage => throw new NotImplementedException();
  public Suit? Trump => throw new NotImplementedException();
  public IReadOnlyList<Card> Hand => throw new NotImplementedException();
  public IReadOnlySet<Card> Playable => throw new NotImplementedException();
  public PlayerView? At(int seat) => throw new NotImplementedException();
  public SeatPosition PositionOf(int seat) => throw new NotImplementedException();
  public int SeatAt(SeatPosition position) => throw new NotImplementedException();
  public string NameOf(int seat) => throw new NotImplementedException();
  public bool IsUs(int seat) => throw new NotImplementedException();
  public string? PartnerName => throw new NotImplementedException();
  public int ScoreUs => throw new NotImplementedException();
  public int ScoreThem => throw new NotImplementedException();
  public int TricksUs => throw new NotImplementedException();
  public int TricksThem => throw new NotImplementedException();
  public bool IsSittingOut(int seat) => throw new NotImplementedException();
  public bool IsDealer => throw new NotImplementedException();
  public bool IsTurn(int seat) => throw new NotImplementedException();
  public bool IsMyTurn => throw new NotImplementedException();
  public int TrickNumber => throw new NotImplementedException();
  public Suit? Led => throw new NotImplementedException();
  public bool MustFollow => throw new NotImplementedException();
  public string? FollowHint => throw new NotImplementedException();
  public string? Need => throw new NotImplementedException();
  public string? NeedSentence => throw new NotImplementedException();
  public IReadOnlyList<BidLine> Bids => throw new NotImplementedException();
  public string? BidOrder => throw new NotImplementedException();
  public IReadOnlyList<TrickSlot> TrickSlots => throw new NotImplementedException();
  public bool ShowingLastTrick => throw new NotImplementedException();
  public string Status => throw new NotImplementedException();
  public static string BidText(Bid bid) => throw new NotImplementedException();
  public static string SuitName(Suit suit) => throw new NotImplementedException();
}
