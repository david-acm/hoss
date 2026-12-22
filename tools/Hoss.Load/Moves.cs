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
/// the swap: any suit, any card of the hand), so the runner holds no copy of the game's rules. It plays like a plain
/// sensible person, so games end and tables turn over: it bids what its hand and a partner are worth (Hoss.Shared's
/// <see cref="HandStrength"/>, the bid hint's estimate), names its best trump, leads its strongest card, takes an
/// opponent's trick with its weakest winner and plays low otherwise. Pure: random choices come from the given Random.
/// </summary>
public static class MovePicker
{
  /// <summary>How often a person whose hand could go alone does (a Hoss starts the swap, which a load should exercise too).</summary>
  public const double HossChance = 0.5;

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
      GameStage.Bidding => view.LegalBids.Count == 0 ? null : new PlaceBid(ChooseBid(view.LegalBids, view.Hand, random)),
      GameStage.SelectingTrump => view.Hand.Count == 0 ? null : new NameTrump(HandStrength.Best(view.Hand, HandStrength.Tricks)),
      GameStage.Exchanging when view.PartnerAsk is null && view.LoneSeat == me.Seat => Ask(view.Hand, random),
      GameStage.Exchanging when view.PartnerAsk is not null && view.SittingOut == me.Seat && view.Hand.Count > 0 =>
        new GiveCard(view.Hand[random.Next(view.Hand.Count)]),
      GameStage.Playing => view.LegalPlays.Count == 0 ? null : new PlayCard(ChooseCard(view, me, random)),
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

  private static Bid ChooseBid(IReadOnlyList<Bid> legal, IReadOnlyList<Card> hand, Random random)
  {
    if (hand.Count == 0)
      return legal.Contains(Bid.Pass) ? Bid.Pass : legal[0];

    var best = HandStrength.Best(hand, HandStrength.Tricks);
    var alone = legal.Where(b => b is Bid.Hoss or Bid.DoubleHoss).ToList();
    if (alone.Count > 0 && HandStrength.Losers(hand, best) <= 1 && random.NextDouble() < HossChance)
      return alone[0];

    var worth = (int)Math.Floor(HandStrength.Tricks(hand, best) + PartnerTricks);
    var numbers = legal.Where(b => b is not (Bid.Pass or Bid.Hoss or Bid.DoubleHoss)).ToList();
    var affordable = numbers.Where(b => (int)b <= worth).ToList();
    if (affordable.Count > 0)
      return affordable.Max();
    if (legal.Contains(Bid.Pass))
      return Bid.Pass;
    return numbers.Count > 0 ? numbers.Min() : legal[0];   // a dealer who may not pass bids as low as allowed
  }

  private static Card ChooseCard(GameResponse view, PlayerView me, Random random)
  {
    var legal = view.LegalPlays;
    if (view.Trump is not { } trump)
      return legal[random.Next(legal.Count)];

    var plays = view.CurrentTrick?.Plays ?? [];
    if (plays.Count == 0)
      return legal.MaxBy(c => Trumps.Strength(c, trump))!;   // lead: strongest

    var led = Trumps.EffectiveSuit(plays[0].Card, trump);
    var winning = plays[Trumps.WinningPlay([.. plays.Select(p => p.Card)], trump)];
    var weakest = legal.MinBy(c => Trumps.Strength(c, trump, led))!;
    if (view.Players.FirstOrDefault(p => p.Seat == winning.Seat)?.Team == me.Team)
      return weakest;   // the partner has it: play low

    var bar = Trumps.Strength(winning.Card, trump, led);
    var winners = legal.Where(c => Trumps.Strength(c, trump, led) > bar).ToList();
    return winners.Count > 0 ? winners.MinBy(c => Trumps.Strength(c, trump, led))! : weakest;
  }

  /// <summary>The lone player's swap: half the time play the six dealt, else ask for the partner's best card, discarding one.</summary>
  private static AskPartner Ask(IReadOnlyList<Card> hand, Random random) =>
    hand.Count == 0 || random.NextDouble() < 0.5
      ? new AskPartner(new PartnerAsk(PartnerCardRequest.Skip, null), null)
      : new AskPartner(new PartnerAsk(PartnerCardRequest.BestCard, null), hand[random.Next(hand.Count)]);
}
