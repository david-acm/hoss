namespace Hoss.Features.GetFeatures;

/// <summary>
/// Every feature flag Hoss reads, and what each is when it is not set or the flag store can't be reached
/// (docs/feature-flags.md). The one place a flag is named: the server reads them from Azure App Configuration (or the
/// <c>FeatureManagement</c> configuration section), the web page and the iOS app read them through
/// <see cref="FeatureFlags"/>, and <c>GET /api/features</c> answers with exactly these names. Features already shipped
/// default to on, so a missing store changes nothing a player has; new ones default to off until the owner turns them on.
/// </summary>
public static class HossFeatures
{
  /// <summary>The flags' route for the iOS app: <c>{ name: bool }</c> for every name here, nothing else.</summary>
  public const string Route = "/api/features";

  // Shipped: on unless switched off.

  /// <summary>Each theme its own sound set (#169). Off: every theme plays neon's set.</summary>
  public const string ThemeSounds = nameof(ThemeSounds);

  /// <summary>Background music (#170). Off: no Music switch and no music, whatever the player chose.</summary>
  public const string Music = nameof(Music);

  /// <summary>The Christmas layer from Dec 1 to Jan 6 (#168). Off: no seasonal layer, even in season.</summary>
  public const string Christmas = nameof(Christmas);

  // New: off until switched on (each wired by its own change).

  public const string LearnMode = nameof(LearnMode);

  /// <summary>
  /// The first game (Pages/Learn, docs/first-game.md): a new player's first screen is a card to play, then four scripted
  /// hands with one thing to tap at a time. Off: new players land on the landing page as before, and LEARN TO PLAY is
  /// <see cref="LearnMode"/>'s.
  /// </summary>
  public const string TapAndSee = nameof(TapAndSee);
  public const string BidHint = nameof(BidHint);

  /// <summary>
  /// Guided mode says why the trick just taken was won ("9♥ won: trump beats ♠"), in the status line until the next trick has
  /// something to say and under the last trick's cards. Off: neither shows.
  /// </summary>
  public const string TrickHint = nameof(TrickHint);
  public const string QuickReactions = nameof(QuickReactions);
  public const string Series = nameof(Series);
  public const string Records = nameof(Records);
  public const string BotVoices = nameof(BotVoices);
  public const string SeeTheHands = nameof(SeeTheHands);
  public const string HardBot = nameof(HardBot);
  public const string TipJar = nameof(TipJar);

  /// <summary>
  /// Apple's rating prompt in the iOS app, after a won game or a hand this player's team made a Hoss bid on (issue 303). Off:
  /// never asked, and nothing about it is kept on the device (<c>hoss-rating</c> is neither read nor written).
  /// </summary>
  public const string RatingPrompt = nameof(RatingPrompt);

  /// <summary>
  /// Hoss in Spanish (docs/spanish-glossary.md). Off: every page is English and Settings has no language row, whatever
  /// the device's language or an earlier pick. On: the device's language (any <c>es-*</c> is Spanish) or the player's pick.
  /// </summary>
  public const string Spanish = nameof(Spanish);

  /// <summary>
  /// The table applies a <c>GameChanged</c> push's public view when it safely can, instead of always reading the game
  /// again (#405, docs/decisions/0011-apply-the-push.md): fewer reads of the database. Off: every push is answered with a
  /// re-read, as before.
  /// </summary>
  public const string PushPayload = nameof(PushPayload);

  /// <summary>
  /// The rate limits answer 429 (docs/decisions/0012-rate-limits.md). On by default, so production enforces them (owner
  /// decision, 2026-12-22). Off (staging and dev pin it off for load tests): a request past a limit still goes through,
  /// and the first one per limit, client and window is logged.
  /// </summary>
  public const string RateLimits = nameof(RateLimits);

  /// <summary>
  /// "Play with your family" on the game-won screen after a game with bots (#304): one tap starts a friends table and opens
  /// its lobby, the code and the invite ready. Off: the screen keeps PLAY AGAIN and HOME only.
  /// </summary>
  public const string FamilyInvite = nameof(FamilyInvite);

  /// <summary>
  /// The table being set, line by line, while the server wakes or is slow to answer (docs/waiting.md). Off: the small
  /// "Trying to connect..." and the plain RECONNECTING card, and a call that waits says nothing.
  /// </summary>
  public const string WaitingMessages = nameof(WaitingMessages);

  /// <summary>Every flag and its default, in this order.</summary>
  public static IReadOnlyDictionary<string, bool> Defaults { get; } = new Dictionary<string, bool>
  {
    [ThemeSounds] = true,
    [Music] = true,
    [Christmas] = true,
    [LearnMode] = false,
    [TapAndSee] = false,
    [BidHint] = false,
    [TrickHint] = false,
    [QuickReactions] = false,
    [Series] = false,
    [Records] = false,
    [BotVoices] = false,
    [SeeTheHands] = false,
    [HardBot] = false,
    [Spanish] = false,
    [TipJar] = false,
    [RatingPrompt] = false,
    [PushPayload] = false,
    [RateLimits] = true,
    [FamilyInvite] = false,
    [WaitingMessages] = false,
  };
}
