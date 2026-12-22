using Hoss.Domain;
using Hoss.Features;

namespace Hoss.Ui.Text;

/// <summary>
/// What went wrong, in the player's words (<see cref="GameSession.Problem"/>): a lost answer, an unreachable table, a
/// race, and each rule error the server names by its title (docs/decisions/0010-server-sends-results.md). The app words
/// them; the server's own English detail is shown only for a title this build does not know.
/// </summary>
public sealed record ErrorWords
{
  public required string AnswerLost { get; init; }

  // The reconnect card (Layout/ReconnectModal), rendered statically in both languages.
  public required string Reconnecting { get; init; }
  public required string HoldOn { get; init; }
  /// <summary>Before the seconds Blazor counts down: "Trying again in" (then "N s.").</summary>
  public required string TryingAgainIn { get; init; }
  public required string CantReach { get; init; }
  public required string StillTrying { get; init; }
  public required string TryNow { get; init; }
  public required string Paused { get; init; }
  public required string Resume { get; init; }
  public required string Unreachable { get; init; }

  // The upfront connection status (Layout/ConnectionBanner, issue 332).
  /// <summary>The device has no network, or the server can't be reached.</summary>
  public required string Offline { get; init; }
  public required string TryingToConnect { get; init; }
  /// <summary>The network is back and the server is being reached again.</summary>
  public required string ReconnectingNow { get; init; }
  public required string CreateFailed { get; init; }

  /// <summary>"There's no game 1234."</summary>
  public required Func<int, string> NoSuchGame { get; init; }

  public required string RematchFailed { get; init; }
  public required string Conflict { get; init; }

  /// <summary>Anything else, with its status code: "Something went wrong (500)."</summary>
  public required Func<int, string> Unknown { get; init; }

  public required string PlayerNameRequired { get; init; }
  public required string PlayerNameTaken { get; init; }
  public required string PlayerNameTooLong { get; init; }
  public required string PlayerNameNotAllowed { get; init; }
  public required string TeamFull { get; init; }
  public required string PlayerNotInGame { get; init; }
  public required string PlayerAlreadyReady { get; init; }
  public required string NotDealer { get; init; }
  public required string NotYourTurn { get; init; }
  public required string MustFollowSuit { get; init; }
  public required string CardNotInHand { get; init; }
  public required string BidTooLow { get; init; }
  public required string DealerMustBid { get; init; }
  public required string DoubleHossNotAllowed { get; init; }
  public required string UnknownBid { get; init; }
  public required string WrongStage { get; init; }
  public required string PartnerCardAlreadyAsked { get; init; }
  public required string InvalidPartnerRequest { get; init; }
  public required string DiscardRequired { get; init; }
  public required string NoDiscardOnSkip { get; init; }
  public required string GameNotInPlay { get; init; }
  public required string PlayerLeftTheGame { get; init; }
  public required string NotAPerson { get; init; }
  public required string SeatNotLeft { get; init; }
  public required string PlayerNotLeft { get; init; }
  public required string BotsNeedAHuman { get; init; }
  public required string SeatTokenRequired { get; init; }
  public required string DatabaseUnavailable { get; init; }
  /// <summary>No new table for a while (docs/table-limits.md). The landing page says it on a card of its own (LandingWords.TablesFull).</summary>
  public required string TablesFull { get; init; }

  /// <summary>A ProblemDetails title (a rule error's name) in these words, or null for a title this build does not know.</summary>
  public string? ForTitle(string? title) => title switch
  {
    nameof(Domain.PlayerNameRequired) => PlayerNameRequired,
    nameof(Domain.PlayerNameTaken) => PlayerNameTaken,
    nameof(Domain.PlayerNameTooLong) => PlayerNameTooLong,
    nameof(Domain.PlayerNameNotAllowed) => PlayerNameNotAllowed,
    nameof(Domain.TeamFull) => TeamFull,
    nameof(Domain.PlayerNotInGame) => PlayerNotInGame,
    nameof(Domain.PlayerAlreadyReady) => PlayerAlreadyReady,
    nameof(Domain.NotDealer) => NotDealer,
    nameof(Domain.NotYourTurn) => NotYourTurn,
    nameof(Domain.MustFollowSuit) => MustFollowSuit,
    nameof(Domain.CardNotInHand) => CardNotInHand,
    nameof(Domain.BidTooLow) => BidTooLow,
    nameof(Domain.DealerMustBid) => DealerMustBid,
    nameof(Domain.DoubleHossNotAllowed) => DoubleHossNotAllowed,
    nameof(Domain.UnknownBid) => UnknownBid,
    nameof(Domain.WrongStage) => WrongStage,
    nameof(Domain.PartnerCardAlreadyAsked) => PartnerCardAlreadyAsked,
    nameof(Domain.InvalidPartnerRequest) => InvalidPartnerRequest,
    nameof(Domain.DiscardRequired) => DiscardRequired,
    nameof(Domain.NoDiscardOnSkip) => NoDiscardOnSkip,
    nameof(Domain.GameNotInPlay) => GameNotInPlay,
    nameof(Domain.PlayerLeftTheGame) => PlayerLeftTheGame,
    nameof(Domain.NotAPerson) => NotAPerson,
    nameof(Domain.SeatNotLeft) => SeatNotLeft,
    nameof(Domain.PlayerNotLeft) => PlayerNotLeft,
    "BotsNeedAHuman" => BotsNeedAHuman,
    ProblemTitles.SeatTokenRequired => SeatTokenRequired,
    ProblemTitles.DatabaseUnavailable => DatabaseUnavailable,
    ProblemTitles.TablesFull => TablesFull,
    _ => null,
  };
}
