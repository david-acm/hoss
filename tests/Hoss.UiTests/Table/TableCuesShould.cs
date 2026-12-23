using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The sounds and vibrations of a change, read from the view before and after it: Ana (player 1, seat 0) and Cy
/// (seat 2) are North-South, Ben (seat 1) and Dee (seat 3) East-West; Dee deals.
/// </summary>
public sealed class TableCuesShould
{
  private const int Ana = 1;

  private static readonly CueTiming Timing = new(
    new CardMotion(Play: Ms(400), Stagger: Ms(200), Hold: Ms(700), Collect: Ms(400)), DealStep: Ms(40), DealFlight: Ms(300), Count: Ms(700));

  private static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);

  private static TableCue Cue(GameResponse? before, GameResponse after, TimeSpan leadWait = default) =>
    TableCues.For(before is null ? null : TableView.For(before, Ana), TableView.For(after, Ana), Timing, leadWait);

  [Fact]
  public void StayQuietOnTheFirstLook()
  {
    Cue(null, AnasTurnToFollowSpades()).IsEmpty.Should().BeTrue("a page opening or reloading plays nothing");
  }

  [Fact]
  public void StayQuietWhenNothingChanged()
  {
    var game = AnasTurnToFollowSpades();

    Cue(game, game).IsEmpty.Should().BeTrue();
  }

  [Fact]
  public void TapAndFlickEachOfYourCardsAsItLandsInTheDeal()
  {
    var dealt = Dealt(GameStage.Bidding, dealer: 3, current: 3, "9H", "10H", "JH", "QH", "KH", "AH");

    var cue = Cue(Scored(), dealt);

    // Ana sits left of the dealer: her cards are the 1st, 5th, 9th… of the deal, landing a flight after their step.
    var landings = Enumerable.Range(0, 6).Select(i => Ms(i * 4 * 40 + 300)).ToList();
    cue.Buzzes.Should().Equal(landings.Select(at => new Buzz(Pattern.Deal, at)));
    cue.Tones.Should().Equal(landings.Select(at => new Tone(Sound.Deal, at)));
  }

  [Fact]
  public void DealTheDealersCardsLast()
  {
    var dealt = Dealt(GameStage.Bidding, dealer: 0, current: 1, "9H", "10H", "JH", "QH", "KH", "AH");

    var cue = Cue(Scored(dealer: 0), dealt);

    cue.Buzzes.Select(b => b.At).Should().Equal(Enumerable.Range(0, 6).Select(i => Ms((i * 4 + 3) * 40 + 300)));
  }

  [Fact]
  public void TapEachCardAsItLandsOnTheFeltWithTheStagger()
  {
    var before = Playing(["JH", "JD", "AH", "KS", "10S"], current: 2, leader: 1, plays: [(1, "QS")]);

    var cue = Cue(before, AnasTurnToFollowSpades());

    cue.Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)), new Buzz(Pattern.Card, Ms(600)), new Buzz(Pattern.Turn, Ms(850)));
    cue.Tones.Should().Equal(new Tone(Sound.Card, Ms(400)), new Tone(Sound.Card, Ms(600)), new Tone(Sound.Turn, Ms(850)));
  }

  [Fact]
  public void LetALeadWaitForTheTrickBeingCollected()
  {
    var before = Playing(["KS"], current: 1, leader: 1, plays: []);
    var after = Playing(["KS"], current: 2, leader: 1, plays: [(1, "QS")]);

    Cue(before, after, leadWait: Ms(500)).Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(900)));
  }

  [Fact]
  public void SlamTheRightBarDownWithItsOwnSoundAndAHeavierBuzz()
  {
    // Hearts are trump: Cy's J♥ is the right bar, the highest card.
    var before = Playing(["JD", "AH", "KS"], current: 2, leader: 1, plays: [(1, "QS")]);
    var after = Playing(["JD", "AH", "KS"], current: 3, leader: 1, plays: [(1, "QS"), (2, "JH")]);

    var cue = Cue(before, after);

    cue.Tones.Should().Equal(new Tone(Sound.Slam, Ms(400)));
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Slam, Ms(400)));
  }

  [Fact]
  public void SlamTheRightBarOnItsOwnTurnAmongCardsThatLandTogether()
  {
    var before = Playing(["JD", "AH", "KS"], current: 2, leader: 1, plays: [(1, "QS")]);
    var after = Playing(["JD", "AH", "KS"], current: 0, leader: 1, plays: [(1, "QS"), (2, "9S"), (3, "JH")]);

    var cue = Cue(before, after);

    cue.Tones.Should().Equal(new Tone(Sound.Card, Ms(400)), new Tone(Sound.Slam, Ms(600)), new Tone(Sound.Turn, Ms(850)));
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)), new Buzz(Pattern.Slam, Ms(600)), new Buzz(Pattern.Turn, Ms(850)));
  }

  [Fact]
  public void LandTheLeftBarLikeAnyOtherCard()
  {
    // J♦ is the left bar under hearts: trump, but not the slam.
    var before = Playing(["AH", "KS"], current: 2, leader: 1, plays: [(1, "QS")]);
    var after = Playing(["AH", "KS"], current: 3, leader: 1, plays: [(1, "QS"), (2, "JD")]);

    Cue(before, after).Tones.Should().Equal(new Tone(Sound.Card, Ms(400)));
  }

  [Fact]
  public void LandTheJackOfAnotherSuitLikeAnyOtherCardUnderAnotherTrump()
  {
    var before = Playing(["AH", "KS"], current: 2, leader: 1, plays: [(1, "QS")], trump: Suit.Spades);
    var after = Playing(["AH", "KS"], current: 3, leader: 1, plays: [(1, "QS"), (2, "JH")], trump: Suit.Spades);

    Cue(before, after).Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)));
  }

  [Fact]
  public void SlamTheRightBarThatTakesTheTrick()
  {
    var cue = Cue(BeforeTrick(), AfterTrick(9, [(1, "AS"), (2, "9S"), (3, "KS"), (0, "JH")]));

    cue.Tones.Should().Equal(new Tone(Sound.Slam, Ms(400)), new Tone(Sound.Success, Ms(1100)));
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Slam, Ms(400)), new Buzz(Pattern.TrickWon, Ms(1100)));
  }

  [Fact]
  public void SlamTheRightBarAsTheHandsLastCardLands()
  {
    var last = Scored() with { LastTrick = new TrickView(1, [new(1, Card.Parse("AS")), new(2, Card.Parse("9S")), new(3, Card.Parse("KS")), new(0, Card.Parse("JH"))], WonBy: 0) };

    var cue = Cue(BeforeTrick(), last);

    cue.Tones.Should().Contain(new Tone(Sound.Slam, Ms(400))).And.NotContain(t => t.Sound == Sound.Card);
  }

  [Fact]
  public void SoundTheOutcomeAsATakenTrickIsGathered()
  {
    var cue = Cue(BeforeTrick(), TrumpedTheAce());

    cue.Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)), new Buzz(Pattern.TrickWon, Ms(1100)));
    cue.Tones.Should().Equal(new Tone(Sound.Card, Ms(400)), new Tone(Sound.Success, Ms(1100)));
    cue.CollectEnds.Should().Be(Ms(1500));
  }

  [Fact]
  public void SweepATrickTheOtherTeamTookWithoutAFailSound()
  {
    // Ben's A♠ takes it: whether Ben cheers or Ana groans, a lost trick is only swept, never a fail.
    Cue(BeforeTrick(), BensTrick()).Tones.Should().Equal(new Tone(Sound.Card, Ms(400)), new Tone(Sound.Collect, Ms(1100)));
  }

  [Fact]
  public void PlaceABidWithATok()
  {
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 1);
    var after = before with { CurrentSeat = 2, Bids = [new(2, 1, Bid.Two)] };

    var cue = Cue(before, after);

    cue.Tones.Should().Equal(new Tone(Sound.Bid, TimeSpan.Zero));
    cue.Buzzes.Should().BeEmpty("an opponent's bid does not buzz");
  }

  [Fact]
  public void CueYourMoveWithItsOwnSoundAndPattern()
  {
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 3) with { Bids = [] };
    var after = before with { CurrentSeat = 0, Bids = [new(4, 3, Bid.Pass)] };

    var cue = Cue(before, after);

    cue.Tones.Should().Equal(new Tone(Sound.Bid, TimeSpan.Zero), new Tone(Sound.Turn, Ms(250)));
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Turn, Ms(250)));
  }

  [Fact]
  public void ChimeTheOutcomeAndTheScoreAsTheSummaryOpens()
  {
    var lastTrick = new TrickView(1, [new(1, Card.Parse("AC")), new(2, Card.Parse("10C")), new(3, Card.Parse("KC")), new(0, Card.Parse("9C"))], WonBy: 1);
    var trickFive = new TrickView(2, [new(2, Card.Parse("AD")), new(3, Card.Parse("9D")), new(0, Card.Parse("10D")), new(1, Card.Parse("KD"))], WonBy: 2);
    var before = Playing(["9C"], current: 0, leader: 1, plays: [(1, "AC"), (2, "10C"), (3, "KC")], last: trickFive);

    var cue = Cue(before, Scored(bidder: 0, points: 5) with { LastTrick = lastTrick });

    var opens = Timing.Cards.LastTakenTrick;
    cue.Tones.Should().Equal(new Tone(Sound.Card, Ms(400)), new Tone(Sound.Success, opens), new Tone(Sound.Count, opens + Ms(700)));
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)), new Buzz(Pattern.HandWon, opens));
  }

  [Fact]
  public void SoundFailWhenYourTeamIsSet()
  {
    var before = Playing(["9C"], current: 0, leader: 1, plays: []);

    var cue = Cue(before, Scored(bidder: 0, taken: 2, points: -4, northSouth: 14));

    cue.Tones.Should().Contain(t => t.Sound == Sound.Fail).And.NotContain(t => t.Sound == Sound.Success);
  }

  [Theory]
  [InlineData(Team.NorthSouth, Sound.Fanfare, Pattern.Win)]
  [InlineData(Team.EastWest, Sound.Fall, Pattern.Loss)]
  public void SoundAndBuzzTheEndOfTheGame(Team winner, Sound sound, Pattern pattern)
  {
    var cue = Cue(BeforeTrick(10), Won(winner));

    cue.Tones.Should().Equal(new Tone(sound, TimeSpan.Zero));
    cue.Buzzes.Should().Equal(new Buzz(pattern, TimeSpan.Zero));
  }

  [Fact]
  public void PlayOnlyTheLatestMomentWhenCatchingUpANewHand()
  {
    // A reconnect: the page was on hand 9's play and comes back to hand 10's bidding, three bids in, Ana's turn.
    var after = Dealt(GameStage.Bidding, dealer: 3, current: 3, "9H", "10H", "JH", "QH", "KH", "AH") with
    {
      HandNumber = 10, CurrentSeat = 0, Bids = [new(1, 0, Bid.Pass), new(2, 1, Bid.Two)],
    };
    var before = AnasTurnToFollowSpades() with { CurrentSeat = 2 };

    var cue = Cue(before, after);

    cue.Tones.Select(t => t.Sound).Distinct().Should().Equal(Sound.Deal, Sound.Turn);
    cue.Tones.Should().NotContain(t => t.Sound == Sound.Bid || t.Sound == Sound.Card);
  }

  [Fact]
  public void StayQuietAboutCardsWhenCatchingUpPastTheDeal()
  {
    var before = AnasTurnToFollowSpades() with { CurrentSeat = 2 };
    var after = Playing(["KS"], current: 2, leader: 1, plays: [(1, "QD"), (2, "9D")]) with { HandNumber = 10 };

    Cue(before, after).IsEmpty.Should().BeTrue("a hand the page never saw dealt is not replayed card by card");
  }

  [Theory]
  [InlineData(ReactionKind.TrickWon, 0, ReactionMood.Cheer, Outcome.Success)]
  [InlineData(ReactionKind.TrickWon, 1, ReactionMood.Cheer, Outcome.None)]
  [InlineData(ReactionKind.TrickLost, 1, ReactionMood.Groan, Outcome.Success)]
  [InlineData(ReactionKind.TrickLost, 0, ReactionMood.Groan, Outcome.None)]
  [InlineData(ReactionKind.Trumped, 0, ReactionMood.Cheer, Outcome.Success)]
  [InlineData(ReactionKind.Trumped, 1, ReactionMood.Cheer, Outcome.Fail)]
  [InlineData(ReactionKind.TrumpedVictim, 2, ReactionMood.Groan, Outcome.Fail)]
  [InlineData(ReactionKind.TrumpedVictim, 3, ReactionMood.Groan, Outcome.Success)]
  [InlineData(ReactionKind.HandMade, 2, ReactionMood.Cheer, Outcome.Success)]
  [InlineData(ReactionKind.HandMade, 3, ReactionMood.Cheer, Outcome.Fail)]
  [InlineData(ReactionKind.HossCalled, 1, ReactionMood.Tease, Outcome.None)]
  [InlineData(ReactionKind.StuckDealer, 3, ReactionMood.Tease, Outcome.None)]
  [InlineData(ReactionKind.DoubleHoss, null, ReactionMood.Wow, Outcome.None)]
  [InlineData(ReactionKind.Set, null, ReactionMood.Cheer, Outcome.Success)]
  [InlineData(ReactionKind.Set, null, ReactionMood.Groan, Outcome.Fail)]
  [InlineData(ReactionKind.CleanSweep, null, ReactionMood.Cheer, Outcome.Success)]
  [InlineData(ReactionKind.CleanSweep, null, ReactionMood.Wow, Outcome.Fail)]
  [InlineData(ReactionKind.BigSwing, null, ReactionMood.Cheer, Outcome.Success)]
  [InlineData(ReactionKind.BigSwing, null, ReactionMood.Wow, Outcome.Fail)]
  [InlineData(ReactionKind.GameWon, null, ReactionMood.Cheer, Outcome.Success)]
  [InlineData(ReactionKind.GameLost, null, ReactionMood.Groan, Outcome.Fail)]
  [InlineData(ReactionKind.Void, 0, ReactionMood.Tease, Outcome.None)]
  [InlineData(ReactionKind.Void, 1, ReactionMood.Tease, Outcome.None)]
  public void MapEachShoutToSuccessFailOrNothing(ReactionKind kind, int? seat, ReactionMood mood, Outcome outcome)
  {
    TableCues.OutcomeOf(new Reaction(kind, seat, mood, "!"), Team.NorthSouth).Should().Be(outcome);
  }

  [Fact]
  public void MapEveryKindOfShout()
  {
    var mapped = Enum.GetValues<ReactionKind>()
      .Select(kind => (Action)(() => TableCues.OutcomeOf(new Reaction(kind, 0, ReactionMood.Cheer, "!"), Team.NorthSouth)));

    mapped.Should().AllSatisfy(map => map.Should().NotThrow());
  }

  [Fact]
  public void MergeTapsCloserThanFortyMilliseconds()
  {
    var merged = TableCues.Merge([new(Pattern.Deal, Ms(0)), new(Pattern.Deal, Ms(30)), new(Pattern.Deal, Ms(38)), new(Pattern.Deal, Ms(76)), new(Pattern.Deal, Ms(200))]);

    merged.Select(b => b.At).Should().Equal(Ms(0), Ms(76), Ms(200));
  }

  [Fact]
  public void KeepYourMovesPatternOverATapItWouldMergeWith()
  {
    var merged = TableCues.Merge([new(Pattern.Turn, Ms(320)), new(Pattern.Card, Ms(300))]);

    merged.Should().Equal(new Buzz(Pattern.Turn, Ms(300)));
  }

  /// <summary>A shout's sound comes from its moment, never its words: an emoji alone sounds like the words.</summary>
  [Fact]
  public void SoundAShoutByItsMomentWhateverItSays()
  {
    TableCues.OutcomeOf(new Reaction(ReactionKind.TrickWon, 0, ReactionMood.Cheer, Shout.Only("😎", "Too cool!")), Team.NorthSouth)
      .Should().Be(TableCues.OutcomeOf(new Reaction(ReactionKind.TrickWon, 0, ReactionMood.Cheer, "Aha!"), Team.NorthSouth));
    TableCues.OutcomeOf(new Reaction(ReactionKind.Set, null, ReactionMood.Groan, Shout.Only("😵", "Knocked out!")), Team.NorthSouth)
      .Should().Be(TableCues.OutcomeOf(new Reaction(ReactionKind.Set, null, ReactionMood.Groan, "Ouch!"), Team.NorthSouth));
  }

  [Fact]
  public void ReadTheTimingsFromTheTheme()
  {
    var theme = Hoss.Ui.Theme.HossThemes.All[0];
    var timing = CueTiming.For(theme);

    timing.Cards.Should().Be(CardMotion.For(theme.Palette));
    timing.DealStep.Should().Be(CardMotion.Ms(theme.Motion.DealStep));
    timing.DealFlight.Should().Be(CardMotion.Ms(theme.Motion.Deal));
    timing.Count.Should().Be(CardMotion.Ms(theme.Motion.Count));
  }

  [Fact]
  public void BuzzEveryTrickYourTeamTakesEvenWhenNobodyShouts()
  {
    // Cy (Ana's partner) takes it with the A♠; a hand where the table stays quiet about it (the coin in Reactions).
    var hand = Enumerable.Range(1, 40).First(h =>
      Reactions.Detect(TableView.For(BeforePartnersTrick(h), Ana), TableView.For(PartnersTrick(h), Ana)).Count == 0);

    var cue = Cue(BeforePartnersTrick(hand), PartnersTrick(hand));

    cue.Tones.Should().Contain(new Tone(Sound.Collect, Ms(1100)), "the sound stays a treat for a shout");
    cue.Buzzes.Should().Contain(new Buzz(Pattern.TrickWon, Ms(1100)));
  }

  [Fact]
  public void BuzzSoftlyWhenTheyTakeATrickYourTeamNeeded()
  {
    Cue(BeforeTrick(), BensTrick()).Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)), new Buzz(Pattern.TrickLost, Ms(1100)));
  }

  [Fact]
  public void LeaveATrickTheyTakeOnTheirOwnBidAsATap()
  {
    var theirs = (GameResponse g) => g with { WinningBid = new BidView(2, 1, Bid.Four) };

    Cue(theirs(BeforeTrick()), theirs(BensTrick())).Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)));
  }

  [Theory]
  [InlineData(Bid.Hoss, Pattern.Hoss)]
  [InlineData(Bid.DoubleHoss, Pattern.DoubleHoss)]
  public void RollTheBidTokIntoAHossCall(Bid bid, Pattern pattern)
  {
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 1);
    var after = before with { CurrentSeat = 2, Bids = [new(2, 1, bid)] };

    var cue = Cue(before, after);

    cue.Tones.Should().Equal(new Tone(Sound.Hoss, TimeSpan.Zero));
    cue.Buzzes.Should().Equal(new Buzz(pattern, TimeSpan.Zero));
  }

  [Theory]
  [InlineData(0, 12, Sound.SuccessBig, Pattern.BigWon)]
  [InlineData(1, 12, Sound.FailBig, Pattern.BigLost)]
  public void PlayTheBigOutcomeForAHossHand(int bidder, int points, Sound sound, Pattern pattern)
  {
    var before = Playing(["9C"], current: 0, leader: 1, plays: []);

    var cue = Cue(before, Scored(bidder: bidder, bid: Bid.Hoss, taken: 6, points: points, lone: bidder, northSouth: 18, eastWest: 24));

    cue.Tones.Should().Equal(new Tone(sound, TimeSpan.Zero), new Tone(Sound.Count, Ms(700)));
    cue.Buzzes.Should().Equal(new Buzz(pattern, TimeSpan.Zero));
  }

  [Theory]
  [InlineData(0, -4, 14, 24, Pattern.HandLost)]
  [InlineData(1, -4, 18, 20, Pattern.HandWon)]
  [InlineData(1, 4, 18, 28, Pattern.TrickLost)]
  public void BuzzTheHandFromYourTeamsSide(int bidder, int points, int northSouth, int eastWest, Pattern pattern)
  {
    var before = Playing(["9C"], current: 0, leader: 1, plays: []);

    var cue = Cue(before, Scored(bidder: bidder, taken: points < 0 ? 2 : 4, points: points, northSouth: northSouth, eastWest: eastWest));

    cue.Buzzes.Should().Equal(new Buzz(pattern, TimeSpan.Zero));
  }

  [Fact]
  public void BuzzTheHandsLastTrickWhenYourTeamTookIt()
  {
    // Cy's A♣ takes the sixth trick; the hand's own verdict follows as the summary opens.
    var lastTrick = new TrickView(1, [new(1, Card.Parse("KC")), new(2, Card.Parse("AC")), new(3, Card.Parse("10C")), new(0, Card.Parse("9C"))], WonBy: 2);
    var before = Playing(["9C"], current: 0, leader: 1, plays: [(1, "KC"), (2, "AC"), (3, "10C")]);

    var cue = Cue(before, Scored(bidder: 0, points: 5) with { LastTrick = lastTrick });

    cue.Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)), new Buzz(Pattern.TrickWon, Ms(2100)), new Buzz(Pattern.HandWon, Timing.Cards.LastTakenTrick));
  }

  [Fact]
  public void LandTheGamesLastCardThenSoundTheOutcomeAsTheGameWonScreenOpens()
  {
    // Issue 467: Ana's A♠ takes the game's last trick in front of her.
    var before = Playing(["AS"], current: 0, leader: 1, plays: [(1, "QS"), (3, "9S")]);
    var won = Won() with { LastTrick = new TrickView(1, [new(1, Card.Parse("QS")), new(3, Card.Parse("9S")), new(0, Card.Parse("AS"))], WonBy: 0) };

    var cue = Cue(before, won);

    var opens = Timing.Cards.LastTakenTrick;
    cue.Tones.Should().Equal(new Tone(Sound.Card, Ms(400)), new Tone(Sound.Fanfare, opens));
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)), new Buzz(Pattern.Win, opens));
  }

  [Fact]
  public void GiveASpectatorThePlainOutcomeOfTheGame()
  {
    var cue = TableCues.For(TableView.For(BeforeTrick(10), null), TableView.For(Won(), null), Timing);

    cue.Tones.Should().Equal(new Tone(Sound.Success, TimeSpan.Zero));
    cue.Buzzes.Should().BeEmpty();
  }

  [Fact]
  public void GiveASpectatorOnlyTheTaps()
  {
    var cue = TableCues.For(TableView.For(BeforeTrick(), null), TableView.For(TrumpedTheAce(), null), Timing);

    cue.Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)));
  }

  [Fact]
  public void KeepAMomentsPatternOverATapItWouldMergeWith()
  {
    TableCues.Merge([new(Pattern.Card, Ms(300)), new(Pattern.BigWon, Ms(310))]).Should().Equal(new Buzz(Pattern.BigWon, Ms(300)));
  }

  [Theory]
  [InlineData(Bid.Hoss, Mood.Hoss)]
  [InlineData(Bid.DoubleHoss, Mood.DoubleHoss)]
  public void LiftTheMusicAsAHossIsCalled(Bid bid, Mood mood)
  {
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 1);
    var after = before with { CurrentSeat = 2, Bids = [new(2, 1, bid)] };

    Cue(before, after).Shifts.Should().Equal(new Shift(mood, TimeSpan.Zero));
  }

  [Fact]
  public void LeaveTheMusicAloneThroughAnOrdinaryHand()
  {
    Cue(BeforeTrick(), TrumpedTheAce()).Shifts.Should().BeEmpty();
    Cue(Dealt(GameStage.Bidding, dealer: 3, current: 1), Dealt(GameStage.Bidding, dealer: 3, current: 2) with { Bids = [new(2, 1, Bid.Two)] })
      .Shifts.Should().BeEmpty();
  }

  [Fact]
  public void GoToTheBrinkAsTheLastTrickOnTheLineIsLaidBare()
  {
    // Ana's team bid four and has two; Ana's 10♥ takes the fifth trick: the sixth makes the bid or sets them.
    var before = BeforeTrick() with { TricksTaken = new TricksView(NorthSouth: 2, EastWest: 2) };
    var after = TrumpedTheAce() with { TricksTaken = new TricksView(NorthSouth: 3, EastWest: 2) };

    var cue = Cue(before, after);

    cue.CollectEnds.Should().Be(Ms(1500));
    cue.Shifts.Should().Equal(new Shift(Mood.Brink, Ms(1500)));
    cue.Buzzes.Should().Equal([new Buzz(Pattern.Card, Ms(400)), new Buzz(Pattern.TrickWon, Ms(1100))],
      "the heartbeat beats with the shift itself (hoss-feedback.js), not as a buzz of the cue");
  }

  [Fact]
  public void HitHardAsTheDecidingCardLandsThenBuzzThreeTimesAsYourBidIsMade()
  {
    // The sixth trick on the line: Ana's 10♥ trumps Ben's ace and makes the bid.
    var before = BeforeTrick() with { TricksTaken = new TricksView(NorthSouth: 3, EastWest: 2) };
    var after = Scored(bidder: 0, bid: Bid.Four, taken: 4, points: 4) with { LastTrick = LastTrick(wonBy: 0) };

    var cue = Cue(before, after);

    cue.Buzzes.Should().Equal(new Buzz(Pattern.Decisive, Ms(400)), new Buzz(Pattern.Triumph, Timing.Cards.LastTakenTrick));
    cue.Tones.Should().Contain(new Tone(Sound.Card, Ms(400)), "the card still sounds like a card");
    cue.Tones.Should().Contain(new Tone(Sound.Success, Timing.Cards.LastTakenTrick), "a win keeps its own sound");
    cue.Tones.Select(t => t.Sound).Should().NotContain(Sound.Flatline);
    cue.Shifts.Should().Equal(new Shift(Mood.Hush, Ms(400)), new Shift(Mood.Calm, Timing.Cards.LastTakenTrick));
  }

  [Fact]
  public void FlatlineAsYourBidIsSetOnTheLastTrick()
  {
    // The sixth trick on the line: Ana's 10♠ can't beat Ben's ace, and the bid is set.
    var before = BeforeTrick() with { TricksTaken = new TricksView(NorthSouth: 3, EastWest: 2) };
    var after = Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4) with { LastTrick = LastTrick(wonBy: 1, card: "10S") };

    var cue = Cue(before, after);

    var flat = Ms(400) + TableCues.FlatlineAfter;
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Decisive, Ms(400)), new Buzz(Pattern.Flatline, flat));
    cue.Tones.Should().Contain(new Tone(Sound.Flatline, flat), "the flatline follows the deciding card's hit at once");
    cue.Tones.Select(t => t.Sound).Should().NotContain([Sound.Fail, Sound.FailBig], "the flatline is the loss's sound");
    TableCues.FlatlineAfter.Should().BeLessThan(TimeSpan.FromMilliseconds(500), "the owner's ask: little delay between the heartbeat and the flatline");
    cue.Shifts.Should().Equal(new Shift(Mood.Hush, Ms(400)), new Shift(Mood.Calm, flat + TableCues.FlatlineLength));
  }

  [Fact]
  public void HitHardAsTheCardThatSetsALoneHandLands()
  {
    // Ana went Hoss, Cy sits out: Ben's A♠ takes the second trick and sets her at once.
    var lone = Playing(["10S", "KS"], current: 0, leader: 1, plays: [(1, "AS"), (3, "9S")]) with
    {
      WinningBid = new BidView(1, 0, Bid.Hoss),
      Bids = [new(1, 0, Bid.Hoss)],
      LoneSeat = 0,
      SittingOut = 2,
      TricksTaken = new TricksView(NorthSouth: 1, EastWest: 0),
    };
    var set = Scored(bidder: 0, bid: Bid.Hoss, taken: 1, points: -12, lone: 0, played: 2) with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("AS")), new(3, Card.Parse("9S")), new(0, Card.Parse("10S"))], WonBy: 1),
    };

    var cue = Cue(lone, set);

    var flat = Ms(400) + TableCues.FlatlineAfter;
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Decisive, Ms(400)), new Buzz(Pattern.Flatline, flat));
    cue.Tones.Should().Contain(new Tone(Sound.Flatline, flat), "the flatline follows the deciding card's hit at once");
    cue.Shifts.Should().Equal(new Shift(Mood.Hush, Ms(400)), new Shift(Mood.Calm, flat + TableCues.FlatlineLength));
  }

  [Fact]
  public void KeepTheResultPlainForASpectator()
  {
    var before = BeforeTrick() with { TricksTaken = new TricksView(NorthSouth: 3, EastWest: 2) };
    var after = Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4) with { LastTrick = LastTrick(wonBy: 1, card: "10S") };

    var cue = TableCues.For(TableView.For(before, null), TableView.For(after, null), Timing);

    cue.Buzzes.Select(b => b.Pattern).Should().NotContain([Pattern.Decisive, Pattern.Flatline, Pattern.Triumph]);
    cue.Tones.Select(t => t.Sound).Should().NotContain(Sound.Flatline);
    cue.Shifts.Should().Equal(new Shift(Mood.Hush, Ms(400)), new Shift(Mood.Calm, Timing.Cards.LastTakenTrick));
  }

  [Fact]
  public void SlamTheDecidingRightBarAsAHit()
  {
    var before = BeforeTrick() with { TricksTaken = new TricksView(NorthSouth: 3, EastWest: 2) };
    var after = Scored(bidder: 0, bid: Bid.Four, taken: 4, points: 4) with { LastTrick = LastTrick(wonBy: 0, card: "JH") };

    var cue = Cue(before, after);

    cue.Tones.Should().Contain(new Tone(Sound.Slam, Ms(400)));
    cue.Buzzes.First().Should().Be(new Buzz(Pattern.Decisive, Ms(400)), "the deciding card's hit replaces the slam's thud");
  }

  [Fact]
  public void KeepATapForALastCardThatDecidedNothing()
  {
    // The bid was made already: the last trick only adds a trick.
    var before = BeforeTrick() with { TricksTaken = new TricksView(NorthSouth: 4, EastWest: 1) };
    var after = Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5) with { LastTrick = LastTrick(wonBy: 0) };

    var cue = Cue(before, after);

    cue.Buzzes.First().Should().Be(new Buzz(Pattern.Card, Ms(400)));
    cue.Shifts.Should().BeEmpty();
  }

  [Fact]
  public void ShiftTheMusicButBuzzOnlyTheTapsForASpectator()
  {
    var before = BeforeTrick() with { TricksTaken = new TricksView(NorthSouth: 2, EastWest: 2) };
    var after = TrumpedTheAce() with { TricksTaken = new TricksView(NorthSouth: 3, EastWest: 2) };

    var cue = TableCues.For(TableView.For(before, null), TableView.For(after, null), Timing);

    cue.Shifts.Should().Equal(new Shift(Mood.Brink, Ms(1500)));
    cue.Buzzes.Should().Equal(new Buzz(Pattern.Card, Ms(400)));
  }

  [Fact]
  public void CalmTheMusicAtOnceWhenTheGameEndsOnTheBrink()
  {
    var before = BeforeTrick(10) with { TricksTaken = new TricksView(NorthSouth: 3, EastWest: 2) };

    Cue(before, Won()).Shifts.Should().Equal(new Shift(Mood.Calm, TimeSpan.Zero));
  }

  [Fact]
  public void KeepTheMusicShiftsWhenTwoCuesOfOneMomentAreJoined()
  {
    var deal = new TableCue([], []) { Shifts = [new(Mood.Calm, TimeSpan.Zero)] };
    var hoss = new TableCue([new(Sound.Hoss, TimeSpan.Zero)], []) { Shifts = [new(Mood.Hoss, Ms(10))] };

    deal.With(hoss).Shifts.Should().Equal(new Shift(Mood.Calm, TimeSpan.Zero), new Shift(Mood.Hoss, Ms(10)));
  }

  [Fact]
  public void CountAMusicShiftAloneAsSomethingToPlay()
  {
    (TableCue.None with { Shifts = [new(Mood.Hoss, TimeSpan.Zero)] }).IsEmpty.Should().BeFalse();
  }

  /// <summary>The sixth trick: Ben led A♠, Cy 9♠, Dee K♠, then Ana's <paramref name="card"/>.</summary>
  private static TrickView LastTrick(int wonBy, string card = "10H") =>
    new(1, [new(1, Card.Parse("AS")), new(2, Card.Parse("9S")), new(3, Card.Parse("KS")), new(0, Card.Parse(card))], WonBy: wonBy);

  /// <summary>Hand <paramref name="hand"/>: Ben led Q♠, Cy played A♠, Dee 9♠; Ana to play.</summary>
  private static GameResponse BeforePartnersTrick(int hand) =>
    Playing(hand: ["10S", "KS"], current: 0, leader: 1, plays: [(1, "QS"), (2, "AS"), (3, "9S")]) with { HandNumber = hand };

  /// <summary>Ana follows with 10♠: Cy's A♠ takes it.</summary>
  private static GameResponse PartnersTrick(int hand) => AfterTrick(hand, [(1, "QS"), (2, "AS"), (3, "9S"), (0, "10S")], wonBy: 2);

  /// <summary>Trick 2 of hand <paramref name="hand"/>, hearts trump: Ben led A♠, Cy 9♠, Dee K♠; Ana to play.</summary>
  private static GameResponse BeforeTrick(int hand = 9) =>
    Playing(hand: ["10H", "KS"], current: 0, leader: 1, plays: [(1, "AS"), (2, "9S"), (3, "KS")]) with { HandNumber = hand };

  /// <summary>Ana trumps with 10♥ and takes the trick over Ben's ace.</summary>
  private static GameResponse TrumpedTheAce() => AfterTrick(9, [(1, "AS"), (2, "9S"), (3, "KS"), (0, "10H")]);

  /// <summary>Ana follows with K♠ under Ben's A♠: Ben takes the trick and leads the next.</summary>
  private static GameResponse BensTrick() => AfterTrick(9, [(1, "AS"), (2, "9S"), (3, "KS"), (0, "10S")], wonBy: 1);

  private static GameResponse AfterTrick(int hand, (int Seat, string Card)[] plays, int wonBy = 0) =>
    Playing(hand: ["KS"], current: wonBy, leader: wonBy, plays: [],
      last: new TrickView(1, [.. plays.Select(p => new PlayView(p.Seat, Card.Parse(p.Card)))], WonBy: wonBy)) with
    {
      HandNumber = hand,
      TricksTaken = new TricksView(NorthSouth: 1, EastWest: 1),
    };
}
