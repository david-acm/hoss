using Hoss.Domain;
using Hoss.Features.AddBot;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.CreateGame;
using Hoss.Features.DealHand;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.GivePartnerCard;
using Hoss.Features.JoinGame;
using Hoss.Features.LeaveGame;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.ReadyUp;
using Hoss.Features.Rematch;
using Hoss.Features.ReplaceWithBot;
using Hoss.Features.ReturnToSeat;
using Hoss.Features.SelectTrump;
using Hoss.Features.SubmitFeedback;
using static Hoss.Domain.HossEvents;
using Move = System.Func<System.Collections.Generic.IReadOnlyList<object>>;

namespace Hoss.Tests.Replay;

/// <summary>
/// The moves of a recorded game, each through the decider its endpoint runs. The one part of the recorder that follows the
/// deciders' shapes: to record a commit from before the recorder, copy this folder's code there and fit this file to it.
/// </summary>
public static class SampleMoves
{
  /// <summary>The seconds to answer a Hoss, kept with each Hoss.</summary>
  private const int AnswerSeconds = 5;

  public static IReadOnlyList<object> Create(GameId game) => CreateGameDecider.Decide(new CreateGame(game));

  public static IReadOnlyList<object> Join(HossGame game, string name, Team team) =>
    JoinGameDecider.Decide(new JoinGame(name, team), SeatToken.Hash(Samples.TokenOf(name)), game);

  public static IReadOnlyList<object> AddBot(HossGame game, PlayerId by, Team team, BotLevel level) =>
    AddBotDecider.Decide(new AddBot(by, team, level), game);

  public static IReadOnlyList<object> Ready(HossGame game, PlayerId player) => ReadyUpDecider.Decide(new ReadyUp(player), game);

  public static IReadOnlyList<object> Leave(HossGame game, PlayerId player) => LeaveGameDecider.Decide(new LeaveGame(player), game);

  public static IReadOnlyList<object> StandIn(HossGame game, PlayerId by, Seat seat, BotLevel level) =>
    ReplaceWithBotDecider.Decide(new ReplaceWithBot(by, seat.Number, level), game);

  public static IReadOnlyList<object> Return(HossGame game, PlayerId player) => ReturnToSeatDecider.Decide(new ReturnToSeat(player), game);

  public static IReadOnlyList<object> Rematch(HossGame game, PlayerId player, GameId next) => RematchDecider.Decide(new Rematch(player, next), game);

  public static IReadOnlyList<object> RematchGame(HossGame finished, GameId next) => RematchDecider.NewGame(finished, next);

  /// <summary>Whether a Hoss waits for the others' answers, and time may run out on them.</summary>
  public static bool AnsweringAHoss(HossGame game) => game.AnsweringAHoss;

  public static IReadOnlyList<object> TimeUp(HossGame game) => PlaceBidDecider.TimeUp(game);

  public static IReadOnlyList<Seat> ToMove(HossGame game) => game.ToMove;

  /// <summary>The player's seat waits for them, or a person sits in it.</summary>
  public static bool IsWaiting(SeatedPlayer player) => player.Waiting;

  public static bool IsPerson(SeatedPlayer player) => player.IsPerson;

  public static bool CanLeave => true;

  public static bool HasATimeToAnswer => true;

  /// <summary>What a whole recorded game must have in it: the rarer events of this version.</summary>
  public static IReadOnlyList<Type> RareEvents { get; } = [typeof(V1.PlayerLeft), typeof(V1.BotTookSeat), typeof(V1.PlayerReturned), typeof(V1.PartnerCardGiven)];

  /// <summary>The moves <paramref name="player"/> might make now, legal or not, in the order to try them.</summary>
  public static IEnumerable<Move> Moves(HossGame game, SeatedPlayer player, Random dice)
  {
    var hand = game.Hands.TryGetValue(player.Seat, out var cards) ? cards : [];
    return game.Stage switch
    {
      GameStage.ReadyToDeal => [() => DealHandDecider.Decide(new DealHand(player.Id), new Shuffler(dice).Shuffle(Deck.All), game)],
      GameStage.Bidding => Bids(dice).Select(Move (bid) => () => PlaceBidDecider.Decide(new PlaceBid(player.Id, bid), game, AnswerSeconds)),
      GameStage.SelectingTrump => Shuffled(Enum.GetValues<Suit>()).Select(Move (suit) => () => SelectTrumpDecider.Decide(new SelectTrump(player.Id, suit), game)),
      GameStage.Exchanging when player.Seat == game.LoneSeat => Shuffled<Move>(
      [
        () => Ask(PartnerCardRequest.Skip, null, null),
        () => Ask(PartnerCardRequest.BestCard, null, dice.GetItems([.. hand], 1)[0]),
        () => Ask(PartnerCardRequest.BestOf, dice.GetItems(Enum.GetValues<Suit>(), 1)[0], dice.GetItems([.. hand], 1)[0]),
      ]),
      GameStage.Exchanging => Shuffled(hand).Select(Move (card) => () => GivePartnerCardDecider.Decide(new GivePartnerCard(player.Id, card), game)),
      GameStage.Playing => Shuffled(hand).Select(Move (card) => () => PlayCardDecider.Decide(new PlayCard(player.Id, card), game)),
      _ => [],
    };

    IReadOnlyList<object> Ask(PartnerCardRequest request, Suit? suit, Card? discard) =>
      AskPartnerCardDecider.Decide(new AskPartnerCard(player.Id, request, suit, discard), game);

    T[] Shuffled<T>(IEnumerable<T> items)
    {
      T[] all = [.. items];
      dice.Shuffle(all);
      return all;
    }
  }

  /// <summary>Mostly a pass or a low number, now and then a Hoss, and often a Double Hoss once one can be called.</summary>
  private static IEnumerable<Bid> Bids(Random dice)
  {
    if (dice.Next(12) == 0)
      yield return Bid.Hoss;
    if (dice.Next(3) == 0)
      yield return Bid.DoubleHoss;
    if (dice.Next(2) == 0)
      yield return Bid.Pass;
    for (var bid = Bid.One; bid <= Bid.Six; bid++)
      if (dice.Next(2) == 0)
        yield return bid;
    yield return Bid.Pass;
    for (var bid = Bid.One; bid <= Bid.Six; bid++)
      yield return bid;
  }

  /// <summary>A note of feedback, and the inbox's document made from it.</summary>
  public static (object Event, FeedbackNote Note)? Feedback(Guid id, DateTimeOffset at, FeedbackCategory category)
  {
    var submit = new SubmitFeedback("The left bar is confusing \u2665 \"help\"", category, "/game/100001", 100001, GameStage.Bidding, "wood", "390x844",
      "Sample/1.0 (made up)", Guid.Parse("00000000-0000-4000-8000-000000000002"));
    var submitted = (FeedbackEvents.V2.FeedbackSubmittedV2)SubmitFeedbackDecider.Decide(submit, id).Single();
    return (submitted, FeedbackNoteProjection.Create(HossStore.Wrap(submitted, FeedbackEvents.StreamKeyFor(id), at)));
  }
}
