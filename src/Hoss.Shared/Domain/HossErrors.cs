namespace Hoss.Domain;

/// <summary>
/// Validation-as-events: a decider returns one of these instead of throwing. The endpoint maps the
/// first one to a 400 ProblemDetails and appends nothing, and <c>HossGame</c> has no Apply for
/// them, so they are inert on replay.
/// </summary>
public interface IHossError;

public record PlayerNameRequired : IHossError;

public record PlayerNameTaken(string Name) : IHossError;

public record TeamFull(Team Team) : IHossError;

public record PlayerNotInGame(PlayerId PlayerId) : IHossError;

public record PlayerAlreadyReady(PlayerId PlayerId) : IHossError;

public record WrongStage(GameStage Expected, GameStage Actual) : IHossError;

public record NotDealer(PlayerId PlayerId, Seat Dealer) : IHossError;

public record NotYourTurn(PlayerId PlayerId, Seat CurrentSeat) : IHossError;

public record UnknownBid(Bid Bid) : IHossError;

/// <summary>A non-pass bid must be strictly higher than every earlier bid.</summary>
public record BidTooLow(Bid Bid, Bid Highest) : IHossError;

/// <summary>Stick the dealer (rule 4): the first three passed, so the dealer must bid at least One.</summary>
public record DealerMustBid(PlayerId PlayerId) : IHossError;

/// <summary>Double Hoss is only an overcall of another player's Hoss (rule 5).</summary>
public record DoubleHossNotAllowed(PlayerId PlayerId) : IHossError;

public record UnknownSuit(Suit Suit) : IHossError;

/// <summary>The card is not in the player's hand.</summary>
public record CardNotInHand(PlayerId PlayerId, Card Card) : IHossError;

/// <summary>The player holds a card of the led effective suit, so they must play one (rule 7).</summary>
public record MustFollowSuit(PlayerId PlayerId, Card Card, Suit Led) : IHossError;

/// <summary>The lone player already answered the exchange this hand (rules 7, 8).</summary>
public record PartnerCardAlreadyAsked(PlayerId PlayerId) : IHossError;

/// <summary>
/// Skip and BestCard take no suit; BestOf needs one (rule 8). Also an unknown request or suit.
/// </summary>
public record InvalidPartnerRequest(PartnerCardRequest Request, Suit? Suit) : IHossError;

/// <summary>Asking the partner for a card, the lone player names the card they get rid of in the same move (rule 7).</summary>
public record DiscardRequired(PlayerId PlayerId) : IHossError;

/// <summary>A skip keeps the six dealt cards, so it takes no discard (rule 7).</summary>
public record NoDiscardOnSkip(PlayerId PlayerId) : IHossError;

/// <summary>The level is not one of <see cref="BotLevel"/>.</summary>
public record UnknownBotLevel(BotLevel Level) : IHossError;

/// <summary>A bot may take the last free seat only when a human is seated: no all-bot games run unattended.</summary>
public record BotsNeedAHuman : IHossError;

/// <summary>Leaving, a stand-in bot and coming back exist only while a game is in play (not in the lobby, not once it is won).</summary>
public record GameNotInPlay(GameStage Stage) : IHossError;

/// <summary>The player left the game: they make no move (and cannot leave again) until they come back.</summary>
public record PlayerLeftTheGame(PlayerId PlayerId) : IHossError;

/// <summary>Only a person leaves a game or hands a seat to a bot; a bot's id cannot.</summary>
public record NotAPerson(PlayerId PlayerId) : IHossError;

/// <summary>A bot takes only the seat of a player who left and that no bot has taken yet.</summary>
public record SeatNotLeft(int Seat) : IHossError;

/// <summary>Only a bot has a level to change: that seat is empty or a person sits in it.</summary>
public record SeatNotABot(int Seat) : IHossError;

/// <summary>Only a player who left comes back.</summary>
public record PlayerNotLeft(PlayerId PlayerId) : IHossError;

/// <summary>Feedback needs some text.</summary>
public record FeedbackMessageRequired : IHossError;

/// <summary>Feedback is kept short: at most <paramref name="Max"/> characters once trimmed.</summary>
public record FeedbackMessageTooLong(int Length, int Max) : IHossError;

/// <summary>
/// A name is kept short: at most <paramref name="Max"/> characters as a person counts them (text elements, so an emoji or
/// an accented letter is one), and at most twice that in UTF-16 code units (<see cref="PlayerName"/>).
/// </summary>
public record PlayerNameTooLong(int Length, int Max) : IHossError;

/// <summary>
/// The name holds a word on <see cref="PlayerName"/>'s short blocklist. Names are shown to everyone with the game code.
/// Carries nothing: the name is never logged or echoed.
/// </summary>
public record PlayerNameNotAllowed : IHossError;
