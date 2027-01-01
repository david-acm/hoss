using System.Globalization;
using Hoss.Domain;

namespace Hoss.Ui.Text;

/// <summary>
/// Every line a player reads, in one language: <see cref="English"/> and <see cref="Spanish"/> (Words.English.cs,
/// Words.Spanish.cs; the Spanish follows docs/spanish-glossary.md). Every member is <c>required</c>, so a language that
/// leaves a line out does not compile; <c>WordsShould</c> catches an empty or untranslated one. A line with a name or a
/// number in it is a template (a <see cref="Func{T, TResult}"/>), so each language orders and inflects it freely.
/// <see cref="Layout.LanguageProvider"/> cascades the page's words; a component takes them as
/// <c>[CascadingParameter] public Words W { get; set; } = Words.English;</c> and pure classes take them as a value.
/// Phase 1 of the Spanish version: the landing page, the lobby and the chrome around them; phase 2: the table, the coach
/// and the errors (<see cref="TableWords"/>, <see cref="CoachWords"/>, <see cref="ErrorWords"/>). The shouts, What's new
/// and the legal pages are still English only.
/// </summary>
public sealed partial record Words
{
  public required Language Language { get; init; }

  /// <summary>The page's <c>lang</c> ("en", "es"), so a screen reader pronounces it in its language.</summary>
  public required string Tag { get; init; }

  /// <summary>The culture for dates and numbers: never the ambient one, which on the web is the server's.</summary>
  public required CultureInfo Culture { get; init; }

  public required CornerWords Corner { get; init; }
  public required SettingsWords Settings { get; init; }
  public required SupportWords Support { get; init; }
  public required UpdateWords Update { get; init; }
  public required FeedbackWords Feedback { get; init; }
  public required BotWords Bots { get; init; }
  public required LandingWords Landing { get; init; }
  public required LobbyWords Lobby { get; init; }
  public required InviteWords Invite { get; init; }
  public required LeaveWords Leave { get; init; }
  public required LinkWords Links { get; init; }
  public required PreviewWords Preview { get; init; }
  public required TableWords Table { get; init; }
  public required CoachWords Coach { get; init; }
  public required ErrorWords Errors { get; init; }
  public required WaitingWords Waiting { get; init; }
  public required RulesWords Rules { get; init; }
  public required HowToPlayWords HowToPlay { get; init; }
  public required FirstGameWords FirstGame { get; init; }

  public static Words For(Language language) => language == Language.Spanish ? Spanish : English;
}

/// <summary>The corner bar on every screen (Layout/CornerBar): its buttons' names and hints.</summary>
public sealed record CornerWords
{
  public required string Sound { get; init; }
  public required string SoundOnHint { get; init; }
  public required string MutedHint { get; init; }
  public required string Settings { get; init; }
  public required string Feedback { get; init; }

  /// <summary>The game-won screen's top-left home icon, when SUPPORT takes HOME's place beside PLAY AGAIN.</summary>
  public required string Home { get; init; }
}

/// <summary>The settings sheet (Components/SettingsSheet): each switch's title and line, the theme and the language.</summary>
public sealed record SettingsWords
{
  public required string Title { get; init; }
  public required string Close { get; init; }
  public required string Sound { get; init; }
  public required string SoundLine { get; init; }
  public required string Vibration { get; init; }
  public required string VibrationLine { get; init; }
  public required string Music { get; init; }
  public required string MusicLine { get; init; }
  public required string Guided { get; init; }
  public required string GuidedLine { get; init; }
  public required string Reactions { get; init; }
  public required string ReactionsLine { get; init; }
  public required string Theme { get; init; }

  /// <summary>The wooden table's name (HossThemes.Wood's title in English).</summary>
  public required string Wood { get; init; }

  public required string Neon { get; init; }

  /// <summary>The language row's title. Its two choices are each written in their own language, in no language's words.</summary>
  public required string Language { get; init; }
  public required string SupportHoss { get; init; }
  public required string SupportLine { get; init; }
}

/// <summary>The optional tip/support sheet and game-won link.</summary>
public sealed record SupportWords
{
  public required string Title { get; init; }
  public required string Close { get; init; }
  public required string Line { get; init; }
  public required string Coffee { get; init; }
  public required string Pizza { get; init; }
  public required string Feast { get; init; }
  public required string Thanked { get; init; }
  public required string Failed { get; init; }
  public required string Unavailable { get; init; }
  /// <summary>The game-won screen's support button, beside PLAY AGAIN: short, so it keeps the buttons' height.</summary>
  public required string GameWonButton { get; init; }
  public required string WebSupport { get; init; }
}

/// <summary>
/// What a player reads while the server wakes or is slow to answer (Components/WaitingCard, and the web's reconnect card):
/// one line at a time, each with its own little scene (Components/WaitingArt). Friendly, and never a promise of how long.
/// </summary>
public sealed record WaitingWords
{
  /// <summary>For a screen reader, once, in place of the lines that change.</summary>
  public required string ReadOut { get; init; }

  public required Func<WaitingScene, string> Line { get; init; }

  /// <summary>Beside the Support Hoss button. It must not say that a tip shortens this wait: it doesn't.</summary>
  public required string Support { get; init; }
}

/// <summary>The feedback dialog (Layout/FeedbackButton).</summary>
public sealed record FeedbackWords
{
  public required string Title { get; init; }
  public required string Thanks { get; init; }
  public required string Close { get; init; }
  public required string About { get; init; }
  public required Func<FeedbackCategory, string> Category { get; init; }
  public required string Prompt { get; init; }
  public required string Failed { get; init; }
  public required string Cancel { get; init; }
  public required string Send { get; init; }
}

/// <summary>The bot level sheet (Components/BotLevelSheet) and the bot marker's level (Components/BotMarker).</summary>
public sealed record BotWords
{
  public required string Close { get; init; }
  public required string LastTime { get; init; }

  /// <summary>The tag on the level a bot plays at now, when the sheet changes it.</summary>
  public required string Now { get; init; }

  /// <summary>The level as the sheet and the lobby's marker spell it: EASY.</summary>
  public required Func<BotLevel, string> Level { get; init; }

  /// <summary>The level's line on the sheet: "Relaxed bots · good for learning".</summary>
  public required Func<BotLevel, string> LevelLine { get; init; }

  /// <summary>A bot seat as a screen reader names it: "Easy bot".</summary>
  public required Func<BotLevel, string> Bot { get; init; }

  /// <summary>The lobby's + ADD BOT sheet.</summary>
  public required string AddTitle { get; init; }

  /// <summary>Who the added bot sits with: true for the viewer's own team.</summary>
  public required Func<bool, string> AddLine { get; init; }

  /// <summary>The lobby's sheet for a bot already seated.</summary>
  public required string ChangeTitle { get; init; }

  /// <summary>Which bot the level is for: its name.</summary>
  public required Func<string, string> ChangeLine { get; init; }

  /// <summary>The landing page's PLAY WITH BOTS sheet.</summary>
  public required string PlayTitle { get; init; }

  public required string PlayLine { get; init; }
}

/// <summary>The landing page (Pages/Home), with its strip back to a game and the question before a new one.</summary>
public sealed record LandingWords
{
  public required string Tagline { get; init; }
  public required string YourName { get; init; }
  public required string NamePlaceholder { get; init; }
  public required string NameFirst { get; init; }
  public required string FriendsTitle { get; init; }
  public required string FriendsLine { get; init; }
  public required string BotsTitle { get; init; }
  /// <summary>Under PLAY WITH BOTS while the sheet offers Easy and Medium: "Deal now · Easy or Medium".</summary>
  public required string BotsLine { get; init; }

  /// <summary>Under PLAY WITH BOTS while the sheet offers Hard too (the HardBot flag): "Deal now · Easy, Medium or Hard".</summary>
  public required string BotsLineWithHard { get; init; }
  /// <summary>Over the code field, always on the landing page: "GOT A CODE?".</summary>
  public required string GotACode { get; init; }

  /// <summary>The code field's placeholder: six digits, and the last one joins.</summary>
  public required string CodePlaceholder { get; init; }

  /// <summary>Under the code field when no game has that code: "No game 123456. Check the code."</summary>
  public required Func<int, string> NoSuchGame { get; init; }

  /// <summary>Under the code field when the server can't say whether the game exists.</summary>
  public required string CodeUnreachable { get; init; }

  /// <summary>The greeting to a player whose name this device remembers, said in place of the name field.</summary>
  public required GreetingWords Greetings { get; init; }

  /// <summary>The greeting's button, as a screen reader names it: it opens the name field again.</summary>
  public required string ChangeName { get; init; }

  public required string NewToHoss { get; init; }
  public required string LearnToPlay { get; init; }
  /// <summary>In its place once the lesson is begun, after how much of it is done.</summary>
  public required string KeepLearning { get; init; }
  /// <summary>The App Store download button on iOS mobile web: "Download in the App Store".</summary>
  public required string DownloadInAppStore { get; init; }
  public required string WhatsNew { get; init; }
  public required string Records { get; init; }

  /// <summary>The "new since you last played" card's chrome (the notes themselves are English for now).</summary>
  public required string NewSince { get; init; }

  public required string DismissNews { get; init; }

  /// <summary>After the newest note's title: "· and 2 more".</summary>
  public required Func<int, string> More { get; init; }

  /// <summary>The strip back to a game, as a screen reader names it.</summary>
  public required string BackToYourGame { get; init; }

  /// <summary>The strip's game: "GAME 1234".</summary>
  public required Func<int, string> GameCode { get; init; }

  /// <summary>
  /// Where the game is, in a few words: "Hand 3 · bidding". The number is the hand (in the lobby, the seats taken).
  /// </summary>
  public required Func<GameStage, int, string> Stage { get; init; }

  public required string Us { get; init; }
  public required string Them { get; init; }
  public required string Resume { get; init; }

  /// <summary>The strip's ✕ read out: "Forget game 1234".</summary>
  public required Func<int, string> Forget { get; init; }

  /// <summary>The question before a new game while one is going: "You're still in game 1234".</summary>
  public required Func<int, string> StillIn { get; init; }

  public required string StillInLine { get; init; }
  public required string ResumeAnswer { get; init; }
  public required string StartNew { get; init; }

  // The card over the page while no new table can start (docs/table-limits.md).
  public required string TablesFull { get; init; }
  public required string TablesFullLine { get; init; }
  public required string BotTablesFull { get; init; }
  public required string BotTablesFullLine { get; init; }
  public required string TablesFullOk { get; init; }
  public required string TablesFullRetry { get; init; }
}

/// <summary>The lobby (Pages/Lobby) and its two team panels (Pages/TeamPanel).</summary>
public sealed record LobbyWords
{
  /// <summary>The browser tab: "Hoss · Game 1234".</summary>
  public required Func<int, string> PageTitle { get; init; }

  public required string Back { get; init; }
  public required string Title { get; init; }
  public required string CodeCaption { get; init; }
  public required string YourName { get; init; }
  public required string NamePlaceholder { get; init; }
  public required string NameHelp { get; init; }
  public required string EveryoneReady { get; init; }

  /// <summary>Seats taken while the table fills: "Waiting for players · 3/4".</summary>
  public required Func<int, string> WaitingForPlayers { get; init; }

  /// <summary>Players ready once the table is full: "Waiting for everyone to ready up · 2/4".</summary>
  public required Func<int, string> WaitingForReady { get; init; }

  public required string ReadyButton { get; init; }
  public required string ReadyDone { get; init; }

  public required string Us { get; init; }
  public required string Them { get; init; }
  public required string OpenTeam { get; init; }

  /// <summary>A team named by its players before the viewer sits, the names already joined by <see cref="And"/>.</summary>
  public required Func<string, string> Team { get; init; }

  /// <summary>Between the two names of a team: " &amp; ".</summary>
  public required string And { get; init; }

  public required string EmptySeat { get; init; }
  public required string AddBot { get; init; }

  /// <summary>+ ADD BOT read out, on a team named by its players: "Add a bot to TEAM ALICE".</summary>
  public required Func<string, string> AddBotTo { get; init; }

  /// <summary>+ ADD BOT read out once seated.</summary>
  public required string AddBotToYourTeam { get; init; }

  public required string AddBotToOtherTeam { get; init; }

  /// <summary>A bot's level in its seat, a button, read out: the bot's name and how <see cref="BotWords.Bot"/> names it.</summary>
  public required Func<string, string, string> ChangeLevel { get; init; }

  /// <summary>After the viewer's own name in a seat: " (you)".</summary>
  public required string You { get; init; }

  public required string Join { get; init; }
  public required string Ready { get; init; }
  public required string NotReady { get; init; }
}

/// <summary>INVITE / COPY LINK under the lobby's code (Components/InviteLinks).</summary>
public sealed record InviteWords
{
  public required string Invite { get; init; }
  public required string Copy { get; init; }
  public required string Copied { get; init; }

  /// <summary>The share sheet's title: "Join my Hoss table · code 1234".</summary>
  public required Func<int, string> ShareTitle { get; init; }
}

/// <summary>Leaving a game: the guard on a link out (Components/LeaveGuard) and the table's Leave game question (LeaveConfirm).</summary>
public sealed record LeaveWords
{
  public required string Question { get; init; }
  public required string ComeBack { get; init; }

  /// <summary>The table's question, with what happens to the seat.</summary>
  public required string TableLine { get; init; }

  public required string Stay { get; init; }
  public required string Leave { get; init; }
}

/// <summary>The quiet links to the privacy policy and support pages (Components/LegalLinks). The pages are English for now.</summary>
public sealed record LinkWords
{
  public required string About { get; init; }

  /// <summary>The public guide (Pages/Legal/HowToPlay), at this language's address.</summary>
  public required string HowToPlay { get; init; }

  public required string HowToPlayPath { get; init; }
  public required string Privacy { get; init; }
  public required string Support { get; init; }
}

/// <summary>
/// What a shared link shows in Messages, WhatsApp or a search result (Hoss.Web's LinkPreview): the game's own words, and
/// the invitation's for a link to a table. Never a player's name or anything about the game behind the link.
/// </summary>
public sealed record PreviewWords
{
  public required string Title { get; init; }
  public required string Description { get; init; }
  public required string InviteTitle { get; init; }
  public required string InviteDescription { get; init; }

  /// <summary>The picture (link-preview.jpg) in words.</summary>
  public required string Picture { get; init; }

  /// <summary>The language as Open Graph writes it: "en_US".</summary>
  public required string Locale { get; init; }
}

/// <summary>
/// The landing page's greetings (owner): short, warm, never gendered, each with the player's name. A part of the day
/// has its own lines (from the device's local time, <see cref="Hoss.Ui.Greeter"/>), said along with the any-time ones.
/// Every language has as many lines per part as English (WordsShould).
/// </summary>
public sealed record GreetingWords
{
  /// <summary>Said to a new player as soon as they submit their name: the other lines speak to someone who has played before.</summary>
  public required Func<string, string> Welcome { get; init; }

  public required IReadOnlyList<Func<string, string>> Any { get; init; }
  public required IReadOnlyList<Func<string, string>> Morning { get; init; }
  public required IReadOnlyList<Func<string, string>> Afternoon { get; init; }
  public required IReadOnlyList<Func<string, string>> Evening { get; init; }
  public required IReadOnlyList<Func<string, string>> Night { get; init; }

  /// <summary>The lines said in <paramref name="part"/>: its own first, then the any-time ones.</summary>
  public IReadOnlyList<Func<string, string>> At(DayPart part) =>
  [
    .. part switch
    {
      DayPart.Morning => Morning,
      DayPart.Afternoon => Afternoon,
      DayPart.Evening => Evening,
      _ => Night,
    },
    .. Any,
  ];
}

public sealed record UpdateWords
{
  public required string RecommendedTitle { get; init; }
  public required string RecommendedBody { get; init; }
  public required string RecommendedAction { get; init; }
  public required string Dismiss { get; init; }
  public required string Close { get; init; }
  public required string MandatoryTitle { get; init; }
  public required string MandatoryBody { get; init; }
  public required string MandatoryAction { get; init; }
}

/// <summary>The rules in a few lines (Components/HowHossWorks): the game info sheet, the support page and the guide.</summary>
public sealed record RulesWords
{
  public required IReadOnlyList<string> Lines { get; init; }
}

/// <summary>
/// The public guide (Pages/Legal/HowToPlay): what the rules summary above leaves out. docs/rules.md is its only source;
/// a rule that changes there changes here in the same PR.
/// </summary>
public sealed record HowToPlayWords
{
  /// <summary>The page's title and description, in the browser's tab and in search results.</summary>
  public required string PageTitle { get; init; }

  public required string Description { get; init; }

  public required string Title { get; init; }
  public required string Lead { get; init; }

  /// <summary>The other language's name for this page, in that language.</summary>
  public required string OtherLanguage { get; init; }

  public required string ShortTitle { get; init; }
  public required string TrumpTitle { get; init; }
  public required string Trump { get; init; }
  public required string LeftBar { get; init; }
  public required string OtherSuits { get; init; }
  public required string BiddingTitle { get; init; }
  public required string Bidding { get; init; }
  public required string Example { get; init; }
  public required string HossTitle { get; init; }
  public required string Alone { get; init; }
  public required string Swap { get; init; }
  public required string EndTitle { get; init; }
  public required string End { get; init; }
  public required string PlayTitle { get; init; }
  public required string Play { get; init; }
  public required string PlayLink { get; init; }

  /// <summary>Before the link to the full rules.</summary>
  public required string FullRules { get; init; }
}
