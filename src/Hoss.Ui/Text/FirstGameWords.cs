namespace Hoss.Ui.Text;

/// <summary>
/// The words of the first game (<see cref="FirstGame.FirstGameScript"/>, the <c>TapAndSee</c> flag). A line is what the learner
/// reads at one step, short enough for two or three rows on a phone. Its marks (<see cref="LessonText"/>) say what on the table
/// each word means: a small card, a team's or a red suit's colour, and what the finger points from. A game word is put in square
/// brackets where it is first named ("that's a [TRICK]"), always after the learner has seen the thing itself. In the timeline's
/// words a row before the last (after a line break) is said smaller.
/// </summary>
public sealed record FirstGameWords
{
  // The first screen: one trick, before anything else.
  public required string WhichBeatsTheQueen { get; init; }
  /// <summary>(the card they chose, "AD"): it won.</summary>
  public required Func<string, string> HighestWins { get; init; }
  public required string IKnowHow { get; init; }
  public required string OneWin { get; init; }
  public required string YourName { get; init; }
  public required string NameWhy { get; init; }
  public required string NameDone { get; init; }

  // Around the table.
  /// <summary>The button to the thing tapped before this one: "BACK".</summary>
  public required string Back { get; init; }
  public required string YourTeam { get; init; }
  /// <summary>The lesson's words, as a screen reader names the region.</summary>
  public required string Lesson { get; init; }
  /// <summary>The button under words that ask for nothing else: "NEXT".</summary>
  public required string Next { get; init; }
  /// <summary>The cross at the table, for a screen reader: back to the path.</summary>
  public required string ToThePath { get; init; }

  // The path.
  public required string LearnHoss { get; init; }
  /// <summary>The cross on the path, for a screen reader: the lesson waits where it is.</summary>
  public required string Leave { get; init; }
  /// <summary>(how many are done, 0 to 5): "2 of 5 missions done".</summary>
  public required Func<int, string> MissionsDone { get; init; }
  /// <summary>(the mission, 1 to 5): "MISSION 2 OF 5".</summary>
  public required Func<int, string> MissionOf { get; init; }
  /// <summary>The five missions, in order; the third's and the fifth's are shown over the felt as well.</summary>
  public required IReadOnlyList<string> MissionNames { get; init; }
  /// <summary>(how many taps it takes).</summary>
  public required Func<int, string> Start { get; init; }
  /// <summary>(the tap they stopped at, of how many).</summary>
  public required Func<int, int, string> GoOn { get; init; }
  public required string PlayAgain { get; init; }
  /// <summary>(the mission before it).</summary>
  public required Func<int, string> AfterMission { get; init; }
  /// <summary>The path's end.</summary>
  public required string ARealGame { get; init; }

  // The rewards, a mission each: what was won, and what it means.
  public required IReadOnlyList<string> RewardTitles { get; init; }
  public required IReadOnlyList<string> RewardLines { get; init; }
  /// <summary>The stamp on the other team's broken promise, one word: "SET".</summary>
  public required string SetStamp { get; init; }
  public required string Continue { get; init; }

  // Mission 1: win a trick.
  public required string ATrickIs { get; init; }
  public required string AdaWinsIt { get; init; }
  public required string GotASpade { get; init; }
  public required string BixIsHigher { get; init; }

  // Mission 2: the boss suit.
  public required string CanANineWin { get; init; }
  public required string HeartsAreBoss { get; init; }
  /// <summary>(the diamond they kept, "KD" or "AD").</summary>
  public required Func<string, string> TryYours { get; init; }
  public required string TheyHaveHearts { get; init; }
  public required string OneCardLeft { get; init; }
  public required string AdaSavesIt { get; init; }

  // Mission 3: your promise.
  public required string HowManyDoYouSay { get; init; }
  /// <summary>They said 3.</summary>
  public required string ThreeFits { get; init; }
  /// <summary>They said more.</summary>
  public required string Brave { get; init; }
  public required string CouldPass { get; init; }
  public required string PickSpades { get; init; }
  public required string CanAJackWin { get; init; }
  public required string JackOnTop { get; init; }
  public required string AceOfHearts { get; init; }
  public required string AceOfClubs { get; init; }
  public required string ThatsThree { get; init; }

  // Mission 4: break theirs.
  public required string WinThreeToBreak { get; init; }
  public required string WhichStopsTheKing { get; init; }
  public required string KingIsHigher { get; init; }
  /// <summary>The button that brings their card back.</summary>
  public required string TakeItBack { get; init; }
  public required string StopTheKing { get; init; }
  public required string YourBestCard { get; init; }
  public required string WillAdaHelp { get; init; }
  public required string AdasAce { get; init; }

  // Mission 5: a Hoss.
  public required string TapHoss { get; init; }
  public required string PickHearts { get; init; }
  public required string WhoIsOnTop { get; init; }
  public required string RedJack { get; init; }
  public required string BothJacks { get; init; }
  public required string FourToGo { get; init; }

  // The end of the path.
  public required string YouKnowHoss { get; init; }
  public required string YouNowKnow { get; init; }
  /// <summary>The lesson's six words, in the order they came.</summary>
  public required IReadOnlyList<string> Learned { get; init; }
  /// <summary>What each of <see cref="Learned"/> means, in the same order.</summary>
  public required IReadOnlyList<string> Means { get; init; }
  public required string NextARealOne { get; init; }
  public required string PlayARealOne { get; init; }
  public required string Home { get; init; }

  public required TimelineWords Timeline { get; init; }
}

/// <summary>One game as marbles on a timeline (Components/FirstGame/GameTimeline), on the how-to-play page.</summary>
public sealed record TimelineWords
{
  public required string Title { get; init; }
  public required string Lead { get; init; }
  public required string Watch { get; init; }
  public required string Next { get; init; }
  public required string Again { get; init; }

  public required string OneHand { get; init; }
  public required string SixCards { get; init; }
  public required string Promises { get; init; }
  public required string AdaIsHighest { get; init; }
  public required string PicksTheBoss { get; init; }
  public required string FourCards { get; init; }
  public required string SameSuit { get; init; }
  public required string BossBeatsAll { get; init; }
  public required string SixTimes { get; init; }
  public required string FourPoints { get; init; }
  public required string TooFew { get; init; }
  public required string AgainNewDealer { get; init; }
  public required string QuickGame { get; init; }
  public required string FullGame { get; init; }
  public required string ThirtyOne { get; init; }

  /// <summary>The hand's phases over the board: the deal, the bids, trump, the cards, the points.</summary>
  public required IReadOnlyList<string> Phases { get; init; }
  /// <summary>(a card's name): what a screen reader hears on a winning marble, which says why it won.</summary>
  public required Func<string, string> WhyDid { get; init; }

  public required string HighestPromise { get; init; }
  public required string BestCardWins { get; init; }
  public required string Result { get; init; }
  public required string First { get; init; }
  public required string Hand { get; init; }
  public required string OfFour { get; init; }
  public required string You { get; init; }
}
