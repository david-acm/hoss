using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;

namespace Hoss.Features;

/// <summary>
/// Validation-as-events at the HTTP edge: the first <see cref="IHossError"/> becomes a 400, and one structured
/// log line names the rule it broke (<c>RuleBroken</c>, <c>GameId</c>; docs/telemetry.md). A class rather than
/// a static class only so it can be the endpoints' <c>ILogger&lt;Rejection&gt;</c> category.
/// </summary>
public sealed partial class Rejection
{
  private Rejection() { }

  public static ProblemHttpResult? From(IReadOnlyList<object> events, int gameId, ILogger<Rejection> log)
  {
    if (events.OfType<IHossError>().FirstOrDefault() is not { } error)
      return null;

    Rejected(log, gameId, error.GetType().Name);
    return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: error.GetType().Name, detail: Detail(error));
  }

  /// <summary>
  /// The rule in one plain English sentence (docs/decisions/0010-server-sends-results.md): the app words every title it
  /// knows itself and shows this only for one it does not (a rule error added after it was built). Never echoes what a
  /// player typed.
  /// </summary>
  /// <summary>The detail of a rule error with no sentence of its own yet (<c>RejectionShould</c> fails on one).</summary>
  public const string Unworded = "That move isn't allowed right now.";

  public static string Detail(IHossError error) => error switch
  {
    PlayerNameRequired => "Enter your name first.",
    PlayerNameTaken => "Someone at this table already has that name.",
    PlayerNameTooLong => $"Keep your name to {PlayerName.MaxLength} characters.",
    PlayerNameNotAllowed => "Please pick a different name.",
    TeamFull => "That team is full.",
    PlayerNotInGame => "You're not seated in this game.",
    PlayerAlreadyReady => "You're already ready.",
    WrongStage => "That can't be done right now.",
    NotDealer => "Only the dealer deals.",
    NotYourTurn => "It's not your turn.",
    UnknownBid => "That's not a bid.",
    BidTooLow => "Bid higher than the high bid.",
    DealerMustBid => "Everyone passed, so the dealer must bid.",
    DoubleHossNotAllowed => "A Double Hoss can only answer another player's Hoss.",
    UnknownSuit => "That's not a suit.",
    CardNotInHand => "That card isn't in your hand.",
    MustFollowSuit => "Follow the suit that was led.",
    PartnerCardAlreadyAsked => "The swap was already asked for.",
    InvalidPartnerRequest => "Pick what to ask for.",
    DiscardRequired => "Pick a card to give up.",
    NoDiscardOnSkip => "No card is given up without a swap.",
    UnknownBotLevel => "That's not a bot level.",
    BotsNeedAHuman => "A person has to take the last seat.",
    GameNotInPlay => "The game isn't being played right now.",
    PlayerLeftTheGame => "You left this game. Come back to your seat first.",
    NotAPerson => "Only a person at the table can do that.",
    SeatNotLeft => "A bot already took that seat.",
    SeatNotABot => "There's no bot in that seat.",
    PlayerNotLeft => "You're already in your seat.",
    FeedbackMessageRequired => "Write a few words first.",
    FeedbackMessageTooLong => $"That's too long. Keep it to {Hoss.Features.SubmitFeedback.SubmitFeedback.MaxMessageLength} characters.",
    _ => Unworded,
  };

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: command rejected, {RuleBroken}")]
  private static partial void Rejected(ILogger logger, int gameId, string ruleBroken);
}
