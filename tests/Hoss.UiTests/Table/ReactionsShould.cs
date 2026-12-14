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
    var reactions = Detect(BeforeTrick(), TrumpedTheAce());

    reactions.Should().HaveCount(2);
    var winner = reactions.Single(r => r.Seat == 0);
    (winner.Kind, winner.Mood).Should().Be((ReactionKind.Trumped, ReactionMood.Cheer));
    TrumpedWords.Winner.Words.Should().Contain(winner.Text);
    var victim = reactions.Single(r => r.Seat == 1);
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
    var first = Detect(BeforeTrick(), TrumpedTheAce());
    var again = Detect(BeforeTrick(), TrumpedTheAce());
    var benSees = Reactions.Detect(TableView.For(BeforeTrick(), Ben), TableView.For(TrumpedTheAce(), Ben));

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
    var usual = Detect(BeforeTrick(), TrumpedTheAce()).Single(r => r.Seat == 0).Text;

    Reactions.Pick(list, 6, last: "c").Text.Should().Be("d");
    Reactions.Pick(list, 7, last: "d").Text.Should().Be("a");
    Detect(BeforeTrick(), TrumpedTheAce(), new Dictionary<int, string> { [0] = usual })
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
    SetWords.Theirs.Words.Should().Contain("Set!");
    CleanSweepWords.Ours.Words.Should().Contain("Clean sweep! 🧹");
    GameOverWords.Won.Words.Should().Contain(["In your face!", "Victory! 🏆"]);
    GameOverWords.Lost.Words.Should().Contain(["Next time…", "Rematch!"]);
  }

  /// <summary>
  /// The owner-approved emoji: Unicode 6–11 single code points with emoji presentation of their own (no ZWJ
  /// sequence, skin tone or VS16, which fall back to a black glyph in the display face), none culturally loaded.
  /// </summary>
  private static readonly string[] ApprovedEmoji =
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

  private static GameResponse AfterTrick(int hand, (int Seat, string Card)[] plays) =>
    Playing(hand: ["KS"], current: 0, leader: 0, plays: [],
      last: new TrickView(1, [.. plays.Select(p => new PlayView(p.Seat, Card.Parse(p.Card)))], WonBy: 0)) with
    {
      HandNumber = hand,
      TricksTaken = new TricksView(NorthSouth: 1, EastWest: 1),
    };
}
