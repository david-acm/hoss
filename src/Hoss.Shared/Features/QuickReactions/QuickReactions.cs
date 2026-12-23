namespace Hoss.Features.QuickReactions;

/// <summary>
/// Quick reactions (the <c>QuickReactions</c> feature flag): a seated person taps their own badge and picks one of a fixed
/// set; it pops as a bubble at their seat on every screen at the table. A reaction is <b>ephemeral</b>: one SignalR call
/// to the game hub (<see cref="ReactMethod"/>) relayed to the game's group as <see cref="ReactedMethod"/>, never stored,
/// never in the stream, never logged. The hub checks the seat's token as <c>SeatGuard</c> does and lets a seat react at
/// most once per <see cref="Gap"/>.
/// </summary>
public static class QuickReactions
{
  /// <summary>The hub method a client invokes: <c>React(gameId, playerId, seatToken, reaction)</c> → <see cref="ReactOutcome"/>.</summary>
  public const string ReactMethod = "React";

  /// <summary>What the hub sends the game's group: one <see cref="ReactionSent"/>.</summary>
  public const string ReactedMethod = "Reacted";

  /// <summary>The shortest time between two reactions from one seat (server-enforced).</summary>
  public static readonly TimeSpan Gap = TimeSpan.FromSeconds(3);

  public const string Nice = "nice";
  public const string SorryPartner = "sorry-partner";
  public const string WellPlayed = "well-played";
  public const string Oops = "oops";
  public const string Eyes = "eyes";
  public const string Phew = "phew";
  public const string Party = "party";
  public const string YourTurn = "your-turn";

  // The classic table reactions (#370), English idioms. Added after the first eight, never between them: the released
  // app (build 112) shows an id it doesn't know as nothing, and the bots' answers are seeded by a reaction's place here.
  public const string JiminyChristmas = "jiminy-christmas";
  public const string GoodNightNurse = "good-night-nurse";
  public const string ForPetesSake = "for-petes-sake";
  public const string BlessYourHeart = "bless-your-heart";

  /// <summary>Every reaction id, in the order the fan shows them; the hub accepts nothing else.</summary>
  public static IReadOnlyList<string> All { get; } =
    [Nice, SorryPartner, WellPlayed, Oops, Eyes, Phew, Party, YourTurn, JiminyChristmas, GoodNightNurse, ForPetesSake, BlessYourHeart];

  public static bool IsKnown(string? reaction) => reaction is not null && All.Contains(reaction, StringComparer.Ordinal);
}

/// <summary>
/// A reaction said at a table: <paramref name="Seat"/> said <paramref name="Reaction"/> (an id of
/// <see cref="QuickReactions.All"/>). <paramref name="Reply"/> is a bot's occasional answer, shown a moment later.
/// </summary>
public sealed record ReactionSent(int GameId, int Seat, string Reaction, BotReply? Reply = null);

/// <summary>A bot at the table answering a reaction: the bot's seat and its reaction id.</summary>
public sealed record BotReply(int Seat, string Reaction);

/// <summary>What the hub did with a reaction.</summary>
public enum ReactOutcome
{
  /// <summary>Relayed to the table.</summary>
  Sent,

  /// <summary>Not one of <see cref="QuickReactions.All"/>.</summary>
  UnknownReaction,

  /// <summary>No such game, or no person seated there under that player id (a bot, or someone who left).</summary>
  NotSeated,

  /// <summary>The seat's token is missing or wrong.</summary>
  SeatTokenRequired,

  /// <summary>That seat reacted less than <see cref="QuickReactions.Gap"/> ago.</summary>
  TooSoon,
}
