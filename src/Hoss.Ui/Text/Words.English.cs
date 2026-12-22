using System.Globalization;
using Hoss.Domain;

namespace Hoss.Ui.Text;

public sealed partial record Words
{
  /// <summary>Hoss's own words, exactly as the pages said them before there was a second language.</summary>
  public static Words English { get; } = new()
  {
    Language = Language.English,
    Tag = "en",
    Culture = CultureInfo.GetCultureInfo("en"),
    Corner = new()
    {
      Sound = "Sound",
      SoundOnHint = "Sound on: tap to mute everything",
      MutedHint = "Muted: tap to turn the sound on",
      Settings = "Settings",
      Feedback = "Send feedback",
      Home = "Home",
    },
    Settings = new()
    {
      Title = "SETTINGS",
      Close = "Close settings",
      Sound = "Sound",
      SoundLine = "Soft sounds for cards, tricks and your turn",
      Vibration = "Vibration",
      VibrationLine = "Light taps on a phone as cards land, on your turn and at the end",
      Music = "Music",
      MusicLine = "A quiet tune, one for each theme",
      Guided = "Guided",
      GuidedLine = "Fade and lock cards you can't play (for new players)",
      Reactions = "Reactions",
      ReactionsLine = "Short shouts from the table when something happens",
      Theme = "Theme",
      Wood = "Wooden table",
      Neon = "Neon",
      Language = "Language",
      SupportHoss = "Support Hoss",
      SupportLine = "Optional tips help pay for the server",
    },
    Update = new()
    {
      RecommendedTitle = "UPDATE AVAILABLE",
      RecommendedBody = "A newer version of Hoss is ready on the App Store with the latest fixes and improvements.",
      RecommendedAction = "UPDATE NOW",
      Dismiss = "NOT NOW",
      Close = "Close update notice",
      MandatoryTitle = "UPDATE REQUIRED",
      MandatoryBody = "This version of Hoss is no longer supported. Update from the App Store to keep playing.",
      MandatoryAction = "UPDATE HOSS",
    },
    Support = new()
    {
      Title = "SUPPORT HOSS",
      Close = "Close support",
      Line = "Hoss is free and has no ads. If it brings you joy, an optional tip helps keep the table running.",
      Coffee = "COFFEE",
      Pizza = "PIZZA",
      Feast = "FEAST",
      Thanked = "Thank you for keeping Hoss at the table.",
      Failed = "The tip couldn't be completed. Please try again.",
      Unavailable = "Tips are not available right now.",
      GameWonButton = "SUPPORT",
      WebSupport = "OPEN TIP PAGE",
    },
    Feedback = new()
    {
      Title = "SEND FEEDBACK",
      Thanks = "Thanks! Every note is read.",
      Close = "CLOSE",
      About = "What is it about?",
      Category = category => category switch
      {
        FeedbackCategory.Bug => "BUG",
        FeedbackCategory.Idea => "IDEA",
        _ => "OTHER",
      },
      Prompt = "WHAT HAPPENED, OR WHAT WOULD YOU LIKE?",
      Failed = "Couldn't send it. Your text is still here: try again.",
      Cancel = "CANCEL",
      Send = "SEND",
    },
    Bots = new()
    {
      Close = "Close",
      LastTime = "LAST TIME",
      Level = level => level switch
      {
        BotLevel.Easy => "EASY",
        BotLevel.Medium => "MEDIUM",
        _ => "HARD",
      },
      LevelLine = level => level switch
      {
        BotLevel.Easy => "Relaxed bots · good for learning",
        BotLevel.Medium => "Bid and play like a steady player",
        _ => "Counts every card · plays to win",
      },
      Bot = level => $"{level} bot",
      AddTitle = "ADD A BOT",
      AddLine = us => $"Sits with {(us ? "US" : "THEM")} · ready at once.",
      PlayTitle = "PLAY WITH BOTS",
      PlayLine = "You and a bot partner against two bots.",
    },
    Landing = new()
    {
      Tagline = "4 PLAYERS · 2 TEAMS · FIRST TO 31",
      YourName = "Your name",
      NamePlaceholder = "Your name",
      NameFirst = "Your name first",
      FriendsTitle = "PLAY WITH FRIENDS",
      FriendsLine = "New table · invite by code",
      BotsTitle = "PLAY WITH BOTS",
      BotsLine = "Deal now · Easy or Medium",
      BotsLineWithHard = "Deal now · Easy, Medium or Hard",
      GotACode = "GOT A CODE?",
      CodePlaceholder = "6 digits · you join on the last",
      NoSuchGame = code => $"No game {code}. Check the code.",
      CodeUnreachable = "Can't reach the game server. Try again.",
      Greetings = new()
      {
        Morning = [n => $"A morning game, {n}?", n => $"Coffee and cards, {n}?"],
        Afternoon = [n => $"An afternoon game, {n}?"],
        Evening = [n => $"An evening game, {n}?"],
        Night = [n => $"A night game, {n}?", n => $"Up late, {n}?"],
        Any =
        [
          n => $"Back for more, {n}?",
          n => $"Good to see you, {n}.",
          n => $"Welcome back, {n}.",
          n => $"The table missed you, {n}.",
          n => $"One more game, {n}?",
          n => $"Feeling lucky, {n}?",
          n => $"The cards are waiting, {n}.",
          n => $"Bidding big today, {n}?",
          n => $"Shall we deal, {n}?",
        ],
      },
      ChangeName = "Change name",
      NewToHoss = "New to Hoss?",
      LearnToPlay = "LEARN TO PLAY",
      DownloadInAppStore = "Download in the App Store",
      WhatsNew = "What's new",
      Records = "Records",
      NewSince = "NEW SINCE YOU LAST PLAYED",
      DismissNews = "Dismiss what's new",
      More = count => $"· and {count} more",
      BackToYourGame = "Back to your game",
      GameCode = code => $"GAME {code}",
      Stage = (stage, number) => stage switch
      {
        GameStage.Lobby => $"In the lobby · {number}/4 seated",
        GameStage.ReadyToDeal => $"Hand {number} · dealing",
        GameStage.Bidding => $"Hand {number} · bidding",
        GameStage.SelectingTrump => $"Hand {number} · naming trump",
        GameStage.Exchanging => $"Hand {number} · Hoss swap",
        _ => $"Hand {number} · playing",
      },
      Us = "US",
      Them = "THEM",
      Resume = "Resume",
      Forget = code => $"Forget game {code}",
      StillIn = code => $"You're still in game {code}",
      StillInLine = "Your seat there waits for you; the new game takes its place here.",
      ResumeAnswer = "RESUME",
      StartNew = "START NEW",
      TablesFull = "All tables are full",
      TablesFullLine = "Please try again in a few minutes. You can still join a friend's table with a code.",
      BotTablesFull = "Bot tables are full",
      BotTablesFullLine = "You can still play with friends, or try again in a few minutes.",
      TablesFullOk = "OK",
      TablesFullRetry = "TRY AGAIN",
    },
    Lobby = new()
    {
      PageTitle = code => $"Hoss · Game {code}",
      Back = "Leave lobby",
      Title = "LOBBY",
      CodeCaption = "GAME CODE · SHARE WITH 3 FRIENDS",
      YourName = "YOUR NAME",
      NamePlaceholder = "Your name",
      NameHelp = "Pick a team to sit down.",
      EveryoneReady = "Everyone's ready!",
      WaitingForPlayers = seated => $"Waiting for players · {seated}/4",
      WaitingForReady = ready => $"Waiting for everyone to ready up · {ready}/4",
      ReadyButton = "I'm ready",
      ReadyDone = "You're ready",
      Us = "US",
      Them = "THEM",
      OpenTeam = "OPEN TEAM",
      Team = names => "TEAM " + names,
      And = " & ",
      EmptySeat = "Empty seat",
      AddBot = "ADD BOT",
      AddBotTo = team => $"Add a bot to {team}",
      AddBotToYourTeam = "Add a bot to your team",
      AddBotToOtherTeam = "Add a bot to the other team",
      You = " (you)",
      Join = "Join",
      Ready = "Ready",
      NotReady = "Not ready",
    },
    Invite = new()
    {
      Invite = "INVITE",
      Copy = "COPY LINK",
      Copied = "COPIED",
      ShareTitle = code => $"Join my Hoss table · code {code}",
    },
    Leave = new()
    {
      Question = "Leave the game?",
      ComeBack = "You can come back from the home page.",
      TableLine = "Leave the game? A player at the table can give your seat to a bot; you can come back from the home page.",
      Stay = "STAY",
      Leave = "LEAVE",
    },
    Links = new()
    {
      About = "About Hoss",
      Privacy = "Privacy",
      Support = "Help",
    },
    Preview = new()
    {
      Title = "Hoss: a card game for two teams of two",
      Description = "Bid how many tricks your team will take, name trump, or go Hoss and take all six alone. Play in your browser with friends or bots. No sign-up.",
      InviteTitle = "Join a game of Hoss",
      InviteDescription = "You're invited to a game of Hoss, a card game for two teams of two. Open the link, pick a team and play. No sign-up.",
      Picture = "The Hoss sign, \"Bid big. Go Hoss.\", beside a hand of spades led by the two black jacks.",
      Locale = "en_US",
    },
    Table = EnglishTable(),
    Coach = EnglishCoach(),
    Errors = EnglishErrors(),
  };
}
