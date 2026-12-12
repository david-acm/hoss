using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>What the table animates between the view on screen and the next one (stub).</summary>
public sealed record TableMotion
{
  public static TableMotion None { get; } = new();

  public bool Dealt { get; init; }

  public bool SceneEntered { get; init; }

  public bool ActionEntered { get; init; }

  public IReadOnlySet<int> BidsPlaced { get; init; } = new HashSet<int>();

  public bool HighBidRaised { get; init; }

  public int? TurnArrived { get; init; }

  public int? ScoreUsFrom { get; init; }

  public int? ScoreThemFrom { get; init; }

  public bool BigSwing { get; init; }

  public Card? Discarded { get; init; }

  public Card? Received { get; init; }

  public (SeatPosition From, SeatPosition To)? HandedOver { get; init; }

  public static TableMotion Next(TableMotion current, TableView? before, TableView after) => throw new NotImplementedException();

  public static int DealStep(TableView view, int seat, int card) => throw new NotImplementedException();

  public static (double X, double Y) DealFrom(TableView view, int seat) => throw new NotImplementedException();
}
