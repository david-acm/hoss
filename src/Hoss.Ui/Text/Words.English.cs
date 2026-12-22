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
      HowToPlay = "How to play",
      HowToPlayPath = "/how-to-play",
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
    Rules = new()
    {
      Lines =
      [
        "Four players in two teams; partners sit across. 24 cards, 9 to A; six each.",
        "Bid once each, starting left of the dealer: pass, 1–6 tricks, or Hoss (play alone for all 6). If everyone passes, the dealer must bid.",
        "The high bidder names trump and leads the first trick. The jack of trump (right bar) is highest, then the other jack of that colour (left bar, which counts as trump), then A K Q 10 9 of trump.",
        "Follow the suit that was asked if you can. Highest trump wins, otherwise the highest card of the suit asked.",
        "Only the bidding team scores: the tricks they took if they made the bid, minus the bid if not. The hand ends as soon as they can no longer make it. Hoss is ±12 (Double Hoss ±24), so the first trick the other team takes ends it. First to 31 wins.",
      ],
    },
    HowToPlay = new()
    {
      PageTitle = "How to play Hoss: bidding, trump and the bars",
      Description = "Hoss is a trick-taking card game for two teams of two. Learn how to bid, how trump and its two bars rank, how to go Hoss, and how to score to 31.",
      Title = "How to play Hoss",
      Lead = "Hoss is a trick-taking card game for two teams of two. Every hand, the team that bids highest names trump and tries to take the tricks it bid.",
      OtherLanguage = "Leer en español",
      ShortTitle = "The rules in short",
      TrumpTitle = "Trump and the two bars",
      Trump = "Say the bid winner names spades. The jack of spades is the right bar, the highest card of all. The other black jack, the jack of clubs, is the left bar: the second highest. After them come the ace, king, queen, ten and nine of spades.",
      LeftBar = "The left bar is a spade for the whole hand. It follows when spades are led, and it does not follow clubs.",
      OtherSuits = "The other suits run ace, king, queen, jack, ten, nine. Clubs have no jack this time: it went to trump. Any trump beats any card that isn't trump, and a card of another suit can't win the trick.",
      BiddingTitle = "Bidding",
      Bidding = "A bid is how many of the six tricks your team will take. You pass, or you bid higher than every bid before yours. The dealer bids last. If the first three players pass, the dealer must bid at least 1.",
      Example = "Bid 3 and take 4, and your team scores 4. Take fewer than 3, and it loses 3. The other team scores nothing either way.",
      HossTitle = "Going Hoss",
      Alone = "A Hoss is a bid to take all six tricks alone, while your partner sits the hand out. It ends the bidding, except when the dealer is on the other team: the dealer may still call a Double Hoss. That cancels the Hoss, and the dealer plays alone instead.",
      Swap = "Whoever goes alone may swap one card once trump is named: they pick a card to give up, then ask their partner for their best card, or for their best card of one suit. The partner may give any card they hold.",
      EndTitle = "Hands and the game",
      End = "The bid winner leads the first trick, and whoever wins a trick leads the next. A team that has made its bid plays on, because extra tricks count. The deal then moves one seat clockwise. Scores can go below zero, and the first team to reach 31 or more wins.",
      PlayTitle = "Play a hand",
      Play = "You can play in your browser, with friends or with bots. Easy bots are good for learning.",
      PlayLink = "Play Hoss",
      FullRules = "The full rules, with every decision about the corner cases:",
    },
  };
}
