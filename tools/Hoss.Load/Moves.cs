using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Load;

/// <summary>A virtual person's next move: one of the game's commands, as the table page would send it.</summary>
public abstract record Move(string Step);

public sealed record ReadyUp() : Move("ready");

public sealed record Deal() : Move("deal");

public sealed record PlaceBid(Bid Bid) : Move("bid");

public sealed record NameTrump(Suit Suit) : Move("trump");

public sealed record AskPartner(PartnerAsk Ask, Card? Discard) : Move("ask-partner");

public sealed record GiveCard(Card Card) : Move("give-card");

public sealed record PlayCard(Card Card) : Move("play-card");

/// <summary>
/// What a virtual person does with the table in front of them: only moves the server lists as legal (<see
/// cref="GameResponse.LegalBids"/>, <see cref="GameResponse.LegalPlays"/>) or that need no rule (ready, deal, name trump,
/// the swap: any suit, any card of the hand), so the runner holds no copy of the game's rules. Pure: the random choices come
/// from <paramref name="random"/>.
/// </summary>
public static class MovePicker
{
  /// <summary>How often a person goes alone when they may (a Hoss starts the swap, which a load should exercise too).</summary>
  public const double HossChance = 0.1;

  /// <summary>How often a person passes when they may.</summary>
  public const double PassChance = 0.5;

  /// <summary>The tricks a person counts on from their partner when bidding.</summary>
  public const double PartnerTricks = 1.0;

  /// <summary>The move for <paramref name="playerId"/> on <paramref name="view"/> (their own view), or null when it is not theirs.</summary>
  public static Move? Pick(GameResponse view, int playerId, Random random)
  {
    if (view.Players.FirstOrDefault(p => p.PlayerId == playerId) is not { } me)
      return null;

    if (view.Stage == GameStage.Lobby)
      return me.Ready ? null : new ReadyUp();
    if (view.CurrentSeat != me.Seat)
      return null;

    return view.Stage switch
    {
      GameStage.ReadyToDeal => view.Dealer == me.Seat ? new Deal() : null,
      GameStage.Bidding => view.LegalBids.Count == 0 ? null : new PlaceBid(ChooseBid(view.LegalBids, random)),
      GameStage.SelectingTrump => view.Hand.Count == 0 ? null : new NameTrump(LongestSuit(view.Hand, random)),
      GameStage.Exchanging when view.PartnerAsk is null && view.LoneSeat == me.Seat => Ask(view.Hand, random),
      GameStage.Exchanging when view.PartnerAsk is not null && view.SittingOut == me.Seat && view.Hand.Count > 0 =>
        new GiveCard(view.Hand[random.Next(view.Hand.Count)]),
      GameStage.Playing => view.LegalPlays.Count == 0 ? null : new PlayCard(view.LegalPlays[random.Next(view.LegalPlays.Count)]),
      _ => null,
    };
  }

  /// <summary>
  /// The scored hand whose summary <paramref name="playerId"/> closes now (CONTINUE: the page tells the hub, so a bot
  /// dealer need not wait out its full delay), or null: only between hands, once per hand.
  /// </summary>
  public static int? SummaryToDismiss(GameResponse view, int playerId, int? lastDismissed) =>
    view is { Stage: GameStage.ReadyToDeal, HandNumber: > 0 } && view.LastHand is not null && lastDismissed != view.HandNumber
      && view.Players.Any(p => p.PlayerId == playerId && p.Bot is null)
      ? view.HandNumber
      : null;

  private static Bid ChooseBid(IReadOnlyList<Bid> legal, Random random)
  {
    var alone = legal.Where(b => b is Bid.Hoss or Bid.DoubleHoss).ToList();
    if (alone.Count > 0 && random.NextDouble() < HossChance)
      return alone[random.Next(alone.Count)];
    if (legal.Contains(Bid.Pass) && random.NextDouble() < PassChance)
      return Bid.Pass;

    var numbers = legal.Where(b => b is not (Bid.Pass or Bid.Hoss or Bid.DoubleHoss)).ToList();
    if (numbers.Count > 0)
      return numbers[random.Next(Math.Min(numbers.Count, 2))];   // lowest first: a person seldom jumps the bidding
    return legal[random.Next(legal.Count)];
  }

  private static Suit LongestSuit(IReadOnlyList<Card> hand, Random random)
  {
    var counts = hand.GroupBy(c => c.Suit).Select(g => (Suit: g.Key, Count: g.Count())).ToList();
    var most = counts.Max(c => c.Count);
    var longest = counts.Where(c => c.Count == most).Select(c => c.Suit).ToList();
    return longest[random.Next(longest.Count)];
  }

  /// <summary>The lone player's swap: half the time play the six dealt, else ask for the partner's best card, discarding one.</summary>
  private static AskPartner Ask(IReadOnlyList<Card> hand, Random random) =>
    hand.Count == 0 || random.NextDouble() < 0.5
      ? new AskPartner(new PartnerAsk(PartnerCardRequest.Skip, null), null)
      : new AskPartner(new PartnerAsk(PartnerCardRequest.BestCard, null), hand[random.Next(hand.Count)]);
}
