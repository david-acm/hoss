using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Harness;

/// <summary>
/// Game replies during bidding, as the API would send them: the four players of <see cref="Tables"/>
/// (player id = seat + 1), Ana holding the mock-up's hand. Each builder states the whole reply, the server's results
/// (<see cref="Served"/>) included.
/// </summary>
public static class BiddingTables
{
  /// <summary>The bids so far, in order, and whose turn it is.</summary>
  public static GameResponse Bidding(int dealer, int current, params (int Seat, Bid Bid)[] bids) => Served.Results(
    new(Code, Four, EveryoneReady: true, Cards("AH", "JH", "JD", "KS", "10S", "9C"))
    {
      Stage = GameStage.Bidding,
      HandNumber = 9,
      Dealer = dealer,
      CurrentSeat = current,
      Scores = new ScoresView(NorthSouth: 18, EastWest: 24),
      Bids = [.. bids.Select(b => new BidView(b.Seat + 1, b.Seat, b.Bid))],
    });

  /// <summary>
  /// Dee went Hoss after Ben passed and Cy passed: Ana, Ben and Cy are asked at the same time, and each reads their own seat as the
  /// current one, as the server sends it (<see cref="GameResponse.AskedSeats"/>).
  /// </summary>
  public static GameResponse EveryoneAskedAboutDeesHoss(int current) =>
    Bidding(dealer: 0, current, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Hoss)) with { AskedSeats = [0, 1, 2], AnswerSeconds = 3 };

  /// <summary>The mock-up's moment: Ana deals; Ben bid 2, Cy passed, Dee bid 3, and it is Ana's bid.</summary>
  public static GameResponse AnasBidToBeatThree() =>
    Bidding(dealer: 0, current: 0, (1, Bid.Two), (2, Bid.Pass), (3, Bid.Three));
}
