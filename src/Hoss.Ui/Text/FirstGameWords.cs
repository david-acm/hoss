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
  /// <summary>(the hand, 1 to 4): "HAND 1 OF 4".</summary>
  public required Func<int, string> HandOf { get; init; }
  public required string Skip { get; init; }
  public required string YourTeam { get; init; }
  /// <summary>The lesson's words, as a screen reader names the region.</summary>
  public required string Lesson { get; init; }
  public required string Deal { get; init; }
  public required string NextHand { get; init; }
  /// <summary>The button under words that ask for nothing else: "NEXT".</summary>
  public required string Next { get; init; }

  // Each hand: its title while the cards are dealt, and what to remember on its score.
  public required string WinTricks { get; init; }
  public required string MakeAPromise { get; init; }
  public required string BreakTheirPromise { get; init; }
  public required string GoForAllSix { get; init; }
  public required string Remember { get; init; }
  public required string HighestUnlessTrump { get; init; }
  public required string HighestPicksTrump { get; init; }
  public required string OnlyBiddersScore { get; init; }
  public required string AHossIs { get; init; }

  // Hand 1: the cards.
  public required string HighToLow { get; init; }
  public required string MeetAda { get; init; }
  public required string FourCards { get; init; }
  public required string YouStart { get; init; }
  public required string AdaWinsIt { get; init; }
  public required string GotASpade { get; init; }
  public required string BixIsHigher { get; init; }
  public required string NoSpadesLeft { get; init; }
  public required string CanANineWin { get; init; }
  public required string HeartsAreBoss { get; init; }
  public required string CalledTrump { get; init; }
  /// <summary>(the diamond they kept, "KD" or "AD").</summary>
  public required Func<string, string> TryYours { get; init; }
  public required string TheyHaveHearts { get; init; }
  public required string OneCardLeft { get; init; }
  public required string AdaSavesIt { get; init; }
  public required string AdaPromised { get; init; }
  public required string PromiseKept { get; init; }
  public required string AdaKept { get; init; }

  // Hand 2: your promise.
  public required string YouDeal { get; init; }
  public required string HowManyTricks { get; init; }
  public required string EveryonePromises { get; init; }
  public required string HowManyDoYouSay { get; init; }
  /// <summary>They said 3.</summary>
  public required string ThreeFits { get; init; }
  /// <summary>They said more.</summary>
  public required string Brave { get; init; }
  public required string CouldPass { get; init; }
  public required string HighestPromise { get; init; }
  public required string PickSpades { get; init; }
  public required string WinThree { get; init; }
  public required string CanAJackWin { get; init; }
  public required string JackOnTop { get; init; }
  public required string AceOfHearts { get; init; }
  public required string WeakNine { get; init; }
  public required string WhatBeatsAKing { get; init; }
  public required string ThatsThree { get; init; }
  public required string ExtraOnes { get; init; }
  public required string LastCard { get; init; }
  public required string YouKept { get; init; }

  // Hand 3: stop them.
  public required string CleoPromises { get; init; }
  public required string LetThemTry { get; init; }
  public required string CleoPicks { get; init; }
  public required string WinThreeToBreak { get; init; }
  public required string PlayYourClub { get; init; }
  public required string WhichStopsTheKing { get; init; }
  public required string KingIsHigher { get; init; }
  /// <summary>The button that brings their card back.</summary>
  public required string TakeItBack { get; init; }
  public required string StopTheKing { get; init; }
  public required string ThatsOne { get; init; }
  public required string YourBestCard { get; init; }
  public required string ThatsTwo { get; init; }
  public required string WillAdaHelp { get; init; }
  public required string AdasAce { get; init; }
  public required string TheHandStops { get; init; }
  public required string YouStoppedThem { get; init; }
  public required string TheyBroke { get; init; }

  // Hand 4: a Hoss.
  public required string AllSix { get; init; }
  public required string TapHoss { get; init; }
  public required string PickHearts { get; init; }
  public required string AdaSitsOut { get; init; }
  public required string WhoIsOnTop { get; init; }
  public required string RedToo { get; init; }
  public required string RedJack { get; init; }
  public required string ItBeatHearts { get; init; }
  public required string BothJacks { get; init; }
  /// <summary>(how many tricks are left, the card to tap): "4 to go!", "Last one!" for 1.</summary>
  public required Func<int, string, string> ToGo { get; init; }
  public required string HossMade { get; init; }
  public required string OnYourOwn { get; init; }
  public required string SeeTheScore { get; init; }

  // The end.
  public required string YouWon { get; init; }
  /// <summary>(yours, theirs): "21 to −4".</summary>
  public required Func<int, int, string> Score { get; init; }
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

/// <summary>One game as marbles on a timeline (Components/GameTimeline): the recap after the second hand, and the whole game on the how-to-play page.</summary>
public sealed record TimelineWords
{
  public required string Title { get; init; }
  public required string Lead { get; init; }
  public required string Watch { get; init; }
  public required string Next { get; init; }
  public required string Again { get; init; }
  public required string Skip { get; init; }
  public required string ThirdHand { get; init; }

  public required string OneHand { get; init; }
  /// <summary>Under the recap while it plays by itself.</summary>
  public required string WatchItAgain { get; init; }
  /// <summary>Its end, once it stands still.</summary>
  public required string AskWhy { get; init; }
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
