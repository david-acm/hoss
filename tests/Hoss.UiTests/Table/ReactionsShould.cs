using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The table's reactions, read from the view before and after a change: Ana (player 1, seat 0) and Cy (seat 2)
/// are North-South, Ben (seat 1) and Dee (seat 3) East-West; Dee deals.
/// </summary>
public sealed class ReactionsShould
{
  private const int Ana = 1, Ben = 2;

  [Fact]
  public void StayQuietOnTheFirstLook()
  {
    Reactions.Detect(null, TableView.For(AnasTurnToFollowSpades(), Ana)).Should().BeEmpty();
  }

  [Fact]
  public void StayQuietWhenNothingChanged()
  {
    var game = AnasTurnToFollowSpades();

    Reactions.Detect(TableView.For(game, Ana), TableView.For(game, Ana)).Should().BeEmpty();
  }

  [Fact]
  public void StayQuietAcrossGames()
  {
    var before = TableView.For(BeforeTrick(), Ana);
    var after = TableView.For(TrumpedTheAce() with { GameId = Code + 1 }, Ana);

    Reactions.Detect(before, after).Should().BeEmpty();
  }

  [Fact]
  public void CheerATrumpOverAnAceAndLetItsOwnerGroan()
  {
    // Ana's 10♥ came second (said then, I don't have a ♠): taking Dee's ace now is the cheer.
    var reactions = Detect(BeforeAnaTookIt(), TrumpedTheAceSecond());

    reactions.Should().HaveCount(2);
    var winner = reactions.Single(r => r.Seat == 0);
    (winner.Kind, winner.Mood).Should().Be((ReactionKind.Trumped, ReactionMood.Cheer));
    TrumpedWords.Winner.Words.Should().Contain(winner.Text);
    var victim = reactions.Single(r => r.Seat == 3);
    (victim.Kind, victim.Mood).Should().Be((ReactionKind.TrumpedVictim, ReactionMood.Groan));
    TrumpedWords.Victim.Words.Should().Contain(victim.Text);
  }

  [Fact]
  public void ReactToOnlySomeOrdinaryTricks()
  {
    var said = Enumerable.Range(1, 60).Select(hand => Detect(BeforeTrick(hand), OrdinaryTrick(hand))).ToList();

    said.Count(r => r.Count > 0).Should().BeInRange(18, 42, "about one ordinary trick in two gets a word");
    said.Should().OnlyContain(r => r.Count <= 1);
    said.SelectMany(r => r).Should().OnlyContain(r =>
      (r.Kind == ReactionKind.TrickWon && r.Seat == 0 && TrickWords.Winner.Words.Contains(r.Text))
      || (r.Kind == ReactionKind.TrickLost && r.Seat == 1 && TrickWords.Loser.Words.Contains(r.Text)),
      "the winner cheers or the opponent with the best card (Ben's Q♠) groans");
    said.SelectMany(r => r).Select(r => r.Kind).Distinct().Should().HaveCount(2, "sometimes the winner, sometimes the loser");
  }

  [Fact]
  public void ChooseTheSameWordForTheSameMomentEveryTime()
  {
    var first = Detect(BeforeAnaTookIt(), TrumpedTheAceSecond());
    var again = Detect(BeforeAnaTookIt(), TrumpedTheAceSecond());
    var benSees = Reactions.Detect(TableView.For(BeforeAnaTookIt(), Ben), TableView.For(TrumpedTheAceSecond(), Ben));

    again.Should().Equal(first);
    benSees.Should().BeEquivalentTo(first, "every viewer hears the same word from the same seat");
    first.Single(r => r.Seat == 0).Text.Should()
      .Be(Reactions.Pick(TrumpedWords.Winner, Reactions.Seed(Code, 9, 2, 0, ReactionKind.Trumped)).Text);
  }

  [Fact]
  public void HashTheMomentTheSameWayOnEveryMachine()
  {
    Reactions.Seed(4827, 9, 2, 0, ReactionKind.TrickWon).Should().Be(4275397715u);
    Reactions.Seed(1, 2, 3, 4, (ReactionKind)5).Should().Be(400233476u);
  }

  [Fact]
  public void PickByTheSeed()
  {
    var list = new WordList(ReactionMood.Cheer, ["a", "b", "c", "d"]);

    Reactions.Pick(list, 6).Text.Should().Be("c");
    Reactions.Pick(list, 7).Text.Should().Be("d");
  }

  [Fact]
  public void NeverSayTheSameWordTwiceInARow()
  {
    var list = new WordList(ReactionMood.Cheer, ["a", "b", "c", "d"]);
    var usual = Detect(BeforeAnaTookIt(), TrumpedTheAceSecond()).Single(r => r.Seat == 0).Text;

    Reactions.Pick(list, 6, last: "c").Text.Should().Be("d");
    Reactions.Pick(list, 7, last: "d").Text.Should().Be("a");
    Detect(BeforeAnaTookIt(), TrumpedTheAceSecond(), new Dictionary<int, string> { [0] = usual })
      .Single(r => r.Seat == 0).Text.Should().NotBe(usual);
  }

  [Fact]
  public void LetAnOpponentAnswerAHoss()
  {
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 0);
    var after = before with { CurrentSeat = 3, Bids = [new(Ana, 0, Bid.Hoss)] };

    var reaction = Detect(before, after).Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Seat, reaction.Mood).Should().Be((ReactionKind.HossCalled, 1, ReactionMood.Tease));
    HossWords.Opponent.Words.Should().Contain(reaction.Text);
  }

  [Fact]
  public void BurstOutAtADoubleHossOvercall()
  {
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 3) with { Bids = [new(Ana, 0, Bid.Hoss)] };
    var after = before with
    {
      Stage = GameStage.SelectingTrump, Bids = [new(Ana, 0, Bid.Hoss), new(4, 3, Bid.DoubleHoss)], WinningBid = new(4, 3, Bid.DoubleHoss),
    };

    var reaction = Detect(before, after).Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Centre, reaction.Mood).Should().Be((ReactionKind.DoubleHoss, true, ReactionMood.Wow));
    DoubleHossWords.Table.Words.Should().Contain(reaction.Text);
  }

  [Fact]
  public void LetTheDealerGrumbleWhenStuckWithTheBid()
  {
    var passes = new BidView[] { new(Ana, 0, Bid.Pass), new(Ben, 1, Bid.Pass), new(3, 2, Bid.Pass) };
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 3) with { Bids = passes };
    var after = before with { Stage = GameStage.SelectingTrump, Bids = [.. passes, new(4, 3, Bid.One)], WinningBid = new(4, 3, Bid.One) };

    var reaction = Detect(before, after).Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Seat).Should().Be((ReactionKind.StuckDealer, 3));
    StuckDealerWords.Dealer.Words.Should().Contain(reaction.Text);
  }

  [Fact]
  public void LetTheDealerBidQuietlyWhenNotStuck()
  {
    var bids = new BidView[] { new(Ana, 0, Bid.Pass), new(Ben, 1, Bid.Two), new(3, 2, Bid.Pass) };
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 3) with { Bids = bids };
    var after = before with { Stage = GameStage.SelectingTrump, Bids = [.. bids, new(4, 3, Bid.Three)], WinningBid = new(4, 3, Bid.Three) };

    Detect(before, after).Should().BeEmpty();
  }

  [Fact]
  public void GroanCentreStageWhenWeAreSet()
  {
    var reaction = Detect(AnasTurnToFollowSpades(), Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4, northSouth: 14))
      .Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Centre, reaction.Mood).Should().Be((ReactionKind.Set, true, ReactionMood.Groan));
    SetWords.Ours.Words.Should().Contain(reaction.Text);
  }

  [Fact]
  public void CheerCentreStageWhenTheyAreSet()
  {
    var reaction = Reactions.Detect(TableView.For(AnasTurnToFollowSpades(), Ben),
      TableView.For(Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4, northSouth: 14), Ben)).Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Mood).Should().Be((ReactionKind.Set, ReactionMood.Cheer));
    SetWords.Theirs.Words.Should().Contain(reaction.Text);
  }

  [Fact]
  public void CheerAsATeamWhenWeSetThem()
  {
    SetWords.Theirs.Words.Should().Contain(["We got 'em!", "We showed 'em how!"]);
    SetWords.Theirs.Mood.Should().Be(ReactionMood.Cheer);
  }

  [Fact]
  public void VaryTheCheerFromHandToHandWhenWeSetThem()
  {
    var said = Enumerable.Range(1, 12).Select(hand => Reactions.Detect(
        TableView.For(AnasTurnToFollowSpades() with { HandNumber = hand }, Ben),
        TableView.For(Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4, northSouth: 14) with
        {
          HandNumber = hand,
          LastHand = Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4).LastHand! with { HandNumber = hand },
        }, Ben)).Single().Text)
      .ToList();

    said.Should().OnlyContain(t => SetWords.Theirs.Words.Contains(t));
    said.Distinct().Should().HaveCountGreaterThanOrEqualTo(3, "the same set isn't cheered the same way every time");
  }

  [Fact]
  public void SayIHaveNoneOfTheSuitLedWhenTrumpingIt()
  {
    // Hearts are trump; Ben led Q♠ and Cy, with no spade, trumps with 10♥.
    var reaction = Detect(TrickSoFar((1, "QS")), TrickSoFar((1, "QS"), (2, "10H"))).Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Seat, reaction.Mood).Should().Be((ReactionKind.Void, 2, ReactionMood.Tease));
    reaction.Text.Should().Be($"I don't have a {CardText.Symbol(Suit.Spades)}!");
    VoidWords.For(Suit.Spades).Words.Should().Equal($"I don't have a {CardText.Symbol(Suit.Spades)}!");
  }

  [Theory]
  [InlineData(Suit.Spades, "♠")]
  [InlineData(Suit.Hearts, "♥")]
  [InlineData(Suit.Diamonds, "♦")]
  [InlineData(Suit.Clubs, "♣")]
  public void NameTheSuitLedByItsGlyph(Suit led, string glyph)
  {
    var shout = VoidWords.For(led).Shouts.Should().ContainSingle().Subject;

    shout.Text.Should().StartWith("I don't have a ").And.Contain(glyph).And.EndWith("!");
    shout.Emoji.Should().BeNull("the suit is a glyph in the words, not an emoji");
  }

  [Fact]
  public void SayItForTheLeftBarOnASuitLed()
  {
    // Hearts are trump, so the J♦ is the left bar: Cy has no diamond.
    var reaction = Detect(TrickSoFar((1, "QD")), TrickSoFar((1, "QD"), (2, "JD"))).Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Seat).Should().Be((ReactionKind.Void, 2));
    reaction.Text.Should().Be($"I don't have a {CardText.Symbol(Suit.Diamonds)}!");
  }

  [Theory]
  [InlineData("9H", "10H")]   // trump led, trump followed
  [InlineData("JD", "10H")]   // the left bar led: a trump lead
  [InlineData("QS", "9S")]    // followed suit
  [InlineData("QS", "9D")]    // none of the suit, but no trump either
  public void KeepQuietWhenNoTrumpIsPlayedOnASuitItHasNoneOf(string lead, string played)
  {
    Detect(TrickSoFar((1, lead)), TrickSoFar((1, lead), (2, played))).Should().BeEmpty();
  }

  [Fact]
  public void SayItOncePerPlay()
  {
    var trumped = TrickSoFar((1, "QS"), (2, "10H"));

    Detect(trumped, TrickSoFar((1, "QS"), (2, "10H"), (3, "9S"))).Should().BeEmpty("Cy's trump was already said");
    Detect(trumped, trumped with { Version = 99 }).Should().BeEmpty("a re-read of the same table says nothing");
  }

  [Fact]
  public void SayItForEveryTrumpInOneChange()
  {
    // Cy and Dee both trump Ben's Q♠ before Ana's screen hears of either.
    var reactions = Detect(TrickSoFar((1, "QS")), TrickSoFar((1, "QS"), (2, "10H"), (3, "AH")));

    reactions.Should().HaveCount(2).And.OnlyContain(r => r.Kind == ReactionKind.Void);
    reactions.Select(r => r.Seat).Should().BeEquivalentTo(new int?[] { 2, 3 });
  }

  [Fact]
  public void CheerTheTrumpOrSayTheVoidWhenTheLastCardTrumpsAnAce()
  {
    // Ana, with no spade, trumps Ben's A♠ with the last card: about half the time she cheers the trump, else she says
    // she has no spade (the owner: either, at random); Ben groans at his ace either way.
    var said = Enumerable.Range(1, 60).Select(hand => Detect(BeforeTrick(hand), AfterTrick(hand, [(1, "AS"), (2, "9S"), (3, "KS"), (0, "10H")])))
      .ToList();

    said.Should().OnlyContain(r => r.Single(x => x.Seat == 1).Kind == ReactionKind.TrumpedVictim);
    var ana = said.Select(r => r.Single(x => x.Seat == 0)).ToList();
    ana.Should().OnlyContain(r => (r.Kind == ReactionKind.Trumped && TrumpedWords.Winner.Words.Contains(r.Text))
      || (r.Kind == ReactionKind.Void && r.Text == $"I don't have a {CardText.Symbol(Suit.Spades)}!"));
    ana.Count(r => r.Kind == ReactionKind.Void).Should().BeInRange(18, 42, "roughly half and half");
  }

  [Fact]
  public void ChooseTheTrumpOrTheVoidTheSameWayEveryTime()
  {
    var first = Detect(BeforeTrick(), TrumpedTheAce());

    Detect(BeforeTrick(), TrumpedTheAce()).Should().Equal(first);
    Reactions.Detect(TableView.For(BeforeTrick(), Ben), TableView.For(TrumpedTheAce(), Ben)).Should().BeEquivalentTo(first);
  }

  [Fact]
  public void LetEveryViewerHearTheSameWords()
  {
    var before = TrickSoFar((1, "QS"));
    var after = TrickSoFar((1, "QS"), (2, "10H"));

    Reactions.Detect(TableView.For(before, Ben), TableView.For(after, Ben)).Should().BeEquivalentTo(Detect(before, after));
  }

  [Fact]
  public void MarvelAtALonePlayerTakingAllSix()
  {
    var reaction = Detect(AnasTurnToFollowSpades(), Scored(bidder: 1, bid: Bid.Hoss, taken: 6, points: 12, lone: 1, eastWest: 36))
      .Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Centre, reaction.Mood).Should().Be((ReactionKind.CleanSweep, true, ReactionMood.Wow));
    CleanSweepWords.Theirs.Words.Should().Contain(reaction.Text);
  }

  [Fact]
  public void LetTheBidderCheerAMadeHand()
  {
    var reaction = Detect(AnasTurnToFollowSpades(), Scored(bidder: 2, bid: Bid.Three, taken: 4, points: 4, northSouth: 22))
      .Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Seat, reaction.Mood).Should().Be((ReactionKind.HandMade, 2, ReactionMood.Cheer));
    HandMadeWords.Bidder.Words.Should().Contain(reaction.Text);
  }

  [Fact]
  public void BurstOutWhenTheHandTurnsTheGameAround()
  {
    // 18–24 before; Ana's 5 makes it 25–24.
    var reaction = Detect(AnasTurnToFollowSpades(), Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5, northSouth: 25))
      .Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Centre, reaction.Mood).Should().Be((ReactionKind.BigSwing, true, ReactionMood.Cheer));
    SwingWords.Ours.Words.Should().Contain(reaction.Text);
  }

  [Fact]
  public void CelebrateTheGameWonAndMournTheGameLost()
  {
    var won = Detect(Scored(), Won(Team.NorthSouth)).Should().ContainSingle().Subject;
    var lost = Reactions.Detect(TableView.For(Scored(), Ben), TableView.For(Won(Team.NorthSouth), Ben)).Should().ContainSingle().Subject;

    (won.Kind, won.Centre, won.Mood).Should().Be((ReactionKind.GameWon, true, ReactionMood.Cheer));
    GameOverWords.Won.Words.Should().Contain(won.Text);
    (lost.Kind, lost.Centre, lost.Mood).Should().Be((ReactionKind.GameLost, true, ReactionMood.Groan));
    GameOverWords.Lost.Words.Should().Contain(lost.Text);
  }

  [Fact]
  public void LetTheHandOutshoutItsLastTrick()
  {
    // Ana trumps Ben's ace on the last trick and makes her bid: only the bid made is said.
    var after = Scored(bidder: 0, bid: Bid.Four, taken: 4, points: 4, northSouth: 22) with { LastTrick = TrumpedTheAce().LastTrick };

    var reaction = Detect(BeforeTrick(), after).Should().ContainSingle().Subject;

    (reaction.Kind, reaction.Seat).Should().Be((ReactionKind.HandMade, 0));
  }

  [Theory]
  [InlineData(ReactionKind.Set, true)]
  [InlineData(ReactionKind.CleanSweep, true)]
  [InlineData(ReactionKind.BigSwing, true)]
  [InlineData(ReactionKind.GameWon, true)]
  [InlineData(ReactionKind.GameLost, true)]
  [InlineData(ReactionKind.DoubleHoss, false)]
  [InlineData(ReactionKind.HandMade, false)]
  public void KnowWhichMomentsEndAHand(ReactionKind kind, bool ends)
  {
    new Reaction(kind, null, ReactionMood.Wow, "Wow").EndsHand.Should().Be(ends);
  }

  [Fact]
  public void HushTheSeatsWhenTheCentreBurstsOut()
  {
    // The last trick (Ana trumps Ben's ace) also sets East-West's Hoss: only the burst is said.
    var before = BeforeTrick() with { WinningBid = new(Ben, 1, Bid.Hoss), LoneSeat = 1, SittingOut = 3 };
    var after = Scored(bidder: 1, bid: Bid.Hoss, taken: 5, points: -12, lone: 1, eastWest: 12) with
    {
      LastTrick = TrumpedTheAce().LastTrick,
    };

    var reaction = Detect(before, after).Should().ContainSingle().Subject;

    reaction.Kind.Should().Be(ReactionKind.Set);
  }

  [Fact]
  public void KeepEachWordListShortVariedAndFamilyFriendly()
  {
    ReactionWords.All.Should().HaveCount(16);
    foreach (var list in ReactionWords.All)
    {
      list.Words.Count.Should().BeInRange(4, 8);
      list.Words.Should().OnlyHaveUniqueItems();
      list.Words.Should().OnlyContain(w => w.Length <= 18, "a bubble holds a short shout");
      list.Words.Should().NotContain(w => w.Contains("god", StringComparison.OrdinalIgnoreCase)
        || w.Contains("damn", StringComparison.OrdinalIgnoreCase) || w.Contains("hell", StringComparison.OrdinalIgnoreCase));
    }
  }

  /// <summary>The owner's words, some with the emoji the owner approved after them.</summary>
  [Fact]
  public void SpeakTheOwnersWords()
  {
    TrickWords.Winner.Words.Should().Contain(["Aha!", "Mine!", "Told you so! 😏"]);
    TrickWords.Loser.Words.Should().Contain(["No way!", "So close! 😬", "Dang it!"]);
    HossWords.Opponent.Words.Should().Contain(["We'll see!", "Bold move!", "Big talk!"]);
    DoubleHossWords.Table.Words.Should().Contain("Oh, it's on!");
    SetWords.Ours.Words.Should().Contain(["Got skunked!", "Ouch!"]);
    SetWords.Theirs.Words.Should().Contain(["Set!", "We got 'em!", "We showed 'em how!"]);
    CleanSweepWords.Ours.Words.Should().Contain("Clean sweep! 🧹");
    GameOverWords.Won.Words.Should().Contain(["In your face!", "Victory! 🏆"]);
    GameOverWords.Lost.Words.Should().Contain(["Next time…", "Rematch!"]);
  }

  /// <summary>
  /// The classic table reactions (#370) are said at the table by itself too, by people's seats and bots' alike, each in a
  /// moment of its own mood (owner, Dec 23): English only, since a Spanish table has its own lists.
  /// </summary>
  [Fact]
  public void SayTheClassicTableReactionsInTheirMoments()
  {
    TrickWords.Loser.Words.Should().Contain("For Pete's sake!");
    GameOverWords.Lost.Words.Should().Contain("For Pete's sake!");
    TrumpedWords.Victim.Words.Should().Contain("Good night nurse!");
    CleanSweepWords.Theirs.Words.Should().Contain("Good night nurse!");
    DoubleHossWords.Table.Words.Should().Contain("Jiminy Christmas!");
    SwingWords.Theirs.Words.Should().Contain("Jiminy Christmas!");
    SetWords.Theirs.Words.Should().Contain("Bless your heart.");
  }

  /// <summary>
  /// The owner-approved emoji: Unicode 6–11 single code points with emoji presentation of their own (no ZWJ
  /// sequence, skin tone or VS16, which fall back to a black glyph in the display face), none culturally loaded.
  /// </summary>
  internal static readonly string[] ApprovedEmoji =
  [
    "😏", "😎", "🙌", "😬", "🙈", "🤦", "💥", "😭", "😱", "🤨", "👀", "🐴", "🤠", "🍿", "🙄", "😅", "🎯", "💪", "🤕",
    "😵", "📉", "🎉", "🧹", "✨", "🔥", "🤯", "🚀", "😮", "🏆", "👑", "🥳", "😩",
  ];

  [Fact]
  public void UseOnlyApprovedEmojiOneToAShout()
  {
    foreach (var shout in ReactionWords.All.SelectMany(l => l.Shouts))
    {
      if (shout.Emoji is { } emoji)
      {
        ApprovedEmoji.Should().Contain(emoji, shout.Text);
        emoji.EnumerateRunes().Should().ContainSingle(shout.Text);
      }

      shout.Words.EnumerateRunes().Should().NotContain(r => r.Value >= 0x1F000 || (r.Value >= 0x2600 && r.Value < 0x2800),
        $"\"{shout.Text}\" keeps its emoji apart from its words");
    }
  }

  [Fact]
  public void SayEveryEmojiAloneInWords()
  {
    var alone = ReactionWords.All.SelectMany(l => l.Shouts).Where(s => s.Alone).ToList();

    alone.Should().NotBeEmpty();
    alone.Should().OnlyContain(s => s.Spoken.Any(char.IsLetter) && !s.Spoken.Contains(s.Emoji!), "a screen reader says it in words");
    TrickWords.Winner.Shouts.Should().Contain(Shout.Only("😎", "Too cool!"));
  }

  [Fact]
  public void KeepMostShoutsInWords()
  {
    var shouts = ReactionWords.All.SelectMany(l => l.Shouts).ToList();

    shouts.Count(s => s.Emoji is null).Should().BeGreaterThan(shouts.Count / 2, "the table still talks");
    shouts.Should().Contain(s => s.Alone).And.Contain(s => s.Emoji != null && !s.Alone);
  }

  private static IReadOnlyList<Reaction> Detect(GameResponse before, GameResponse after, IReadOnlyDictionary<int, string>? lastSaid = null) =>
    Reactions.Detect(TableView.For(before, Ana), TableView.For(after, Ana), lastSaid);

  /// <summary>Trick 2 of hand <paramref name="hand"/>, hearts trump: Ben led A♠, Cy 9♠, Dee K♠; Ana to play.</summary>
  private static GameResponse BeforeTrick(int hand = 9) =>
    Playing(hand: ["10H", "KS"], current: 0, leader: 1, plays: [(1, "AS"), (2, "9S"), (3, "KS")]) with { HandNumber = hand };

  /// <summary>Ana trumps with 10♥ and takes the trick over Ben's ace.</summary>
  private static GameResponse TrumpedTheAce() => AfterTrick(9, [(1, "AS"), (2, "9S"), (3, "KS"), (0, "10H")]);

  /// <summary>Ben led Q♠, Cy 9♠, Dee 10♠, Ana takes it with K♠: no trump, no ace beaten.</summary>
  private static GameResponse OrdinaryTrick(int hand) => AfterTrick(hand, [(1, "QS"), (2, "9S"), (3, "10S"), (0, "KS")]);

  /// <summary>Trick 2 of hand 9, hearts trump: Dee led A♠, Ana (no spade) trumped with 10♥, Ben 9♠; Cy to play.</summary>
  private static GameResponse BeforeAnaTookIt() =>
    Playing(hand: ["10H", "KS"], current: 2, leader: 3, plays: [(3, "AS"), (0, "10H"), (1, "9S")]);

  /// <summary>Cy's K♠ ends the trick: Ana's 10♥ takes it over Dee's ace.</summary>
  private static GameResponse TrumpedTheAceSecond() => AfterTrick(9, [(3, "AS"), (0, "10H"), (1, "9S"), (2, "KS")], leader: 3);

  /// <summary>Trick 2 of hand 9 so far, hearts trump, Ben (seat 1) leading; the plays are in table order.</summary>
  private static GameResponse TrickSoFar(params (int Seat, string Card)[] plays) =>
    Playing(hand: ["KS"], current: (plays[^1].Seat + 1) % 4, leader: 1, plays: plays);

  private static GameResponse AfterTrick(int hand, (int Seat, string Card)[] plays, int leader = 1) =>
    Playing(hand: ["KS"], current: 0, leader: 0, plays: [],
      last: new TrickView(leader, [.. plays.Select(p => new PlayView(p.Seat, Card.Parse(p.Card)))], WonBy: 0)) with
    {
      HandNumber = hand,
      TricksTaken = new TricksView(NorthSouth: 1, EastWest: 1),
    };
}
