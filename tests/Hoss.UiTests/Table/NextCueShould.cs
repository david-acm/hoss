using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// When the table's sounds and taps go out, without a page or a clock. What each change sounds like is TableCuesShould's; what
/// reaches the browser is SoundAndVibrationShould's. Ana (seat 0) holds the hand, hearts are trump.
/// </summary>
public sealed class NextCueShould
{
  private const int Ana = 1;

  private static readonly CueTiming Timing = new(
    new CardMotion(Play: Ms(400), Stagger: Ms(200), Hold: Ms(700), Collect: Ms(400)), DealStep: Ms(40), DealFlight: Ms(300), Count: Ms(700));

  private static readonly DateTimeOffset Noon = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

  private readonly NextCue _next = new();

  private static TimeSpan Ms(int ms) => TimeSpan.FromMilliseconds(ms);

  private static TableView Seen(GameResponse game) => TableView.For(game, Ana);

  /// <summary>Ben led Q♠; Cy is to play.</summary>
  private static TableView BenLed() => Seen(Playing(["JH", "KS"], current: 2, leader: 1, plays: [(1, "QS")]));

  /// <summary>Cy followed with 9♠; Dee is to play.</summary>
  private static TableView CyFollowed() => Seen(Playing(["JH", "KS"], current: 3, leader: 1, plays: [(1, "QS"), (2, "9S")]));

  /// <summary>Dee is to play last to Ben's trick.</summary>
  private static TableView BeforeTheTrick() =>
    Seen(Playing(["KD"], current: 3, leader: 0, plays: [(0, "9S"), (1, "AS"), (2, "10S")]));

  /// <summary>Dee played K♠: Ben's ace takes the trick, and he is to lead (or has led <paramref name="lead"/>).</summary>
  private static TableView BenTookIt(string? lead = null) =>
    Seen(Playing(["KD"], current: lead is null ? 1 : 2, leader: 1, plays: lead is null ? [] : [(1, lead)],
      last: new TrickView(0, [new(0, Card.Parse("9S")), new(1, Card.Parse("AS")), new(2, Card.Parse("10S")), new(3, Card.Parse("KS"))], WonBy: 1)) with
    {
      TricksTaken = new TricksView(NorthSouth: 0, EastWest: 2),
    });

  private static TableView DealtToAna() => Seen(Dealt(GameStage.Bidding, dealer: 3, current: 0, "9H", "10H", "JH", "QH", "KH", "AH") with { Bids = [] });

  private static TableView BeforeTheDeal() => Seen(Scored());

  private void Follow(TableView? before, TableView? view, int at = 0, bool held = false) =>
    _next.Follow(before, view, Timing, Noon + Ms(at), held);

  private void ShouldPlay(TableCue expected)
  {
    var cue = _next.Take()!;
    cue.Tones.Should().NotBeEmpty().And.Equal(expected.Tones);
    cue.Buzzes.Should().Equal(expected.Buzzes);
  }

  /// <summary>The trick takes 400 (its last card lands) + 700 (held) + 400 (gathered): it is collected 1.5 s after noon.</summary>
  private void BenTakesTheTrickAtNoon() => Follow(BeforeTheTrick(), BenTookIt());

  [Fact]
  public void PlayNothingWhenTheTableOpensOrIsGone()
  {
    Follow(null, BenLed());
    _next.Take().Should().BeNull("the page just opened");

    Follow(BenLed(), null);
    _next.Take().Should().BeNull("there is no table");
  }

  [Fact]
  public void HoldAChangesCueUntilItIsDrawnAndPlayItOnce()
  {
    Follow(BenLed(), CyFollowed());

    ShouldPlay(TableCues.For(BenLed(), CyFollowed(), Timing));
    _next.Take().Should().BeNull("it has played");
  }

  [Fact]
  public void PlayOnlyTheLatestOfTwoChangesDrawnTogether()
  {
    Follow(BeforeTheDeal(), DealtToAna());
    Follow(BenLed(), CyFollowed());

    _next.Take()!.Tones.Should().Equal(new Tone(Sound.Card, Ms(400)));
  }

  [Fact]
  public void KeepTheCueWhenAChangeWithNothingToPlayFollowsIt()
  {
    Follow(BenLed(), CyFollowed());

    var again = CyFollowed();
    Follow(again, again);

    _next.Take()!.Tones.Should().Equal(new Tone(Sound.Card, Ms(400)));
  }

  [Fact]
  public void PlayNothingWhileThePairingRevealHidesTheHand()
  {
    Follow(BeforeTheDeal(), DealtToAna(), held: true);

    _next.Take().Should().BeNull();
  }

  [Fact]
  public void PlayTheHeldDealAsItIsReleased()
  {
    Follow(BeforeTheDeal(), DealtToAna(), held: true);

    _next.ReleaseDeal(DealtToAna(), Timing);

    ShouldPlay(TableCues.ReleasedDeal(DealtToAna(), Timing));
    _next.Take().Should().BeNull();
  }

  [Fact]
  public void PlayTheReleasedDealAndAMoveMadeMeanwhileAsOneCue()
  {
    _next.ReleaseDeal(DealtToAna(), Timing);

    Follow(BenLed(), CyFollowed());

    var deal = TableCues.ReleasedDeal(DealtToAna(), Timing);
    ShouldPlay(deal.With(TableCues.For(BenLed(), CyFollowed(), Timing)));
    _next.Take().Should().BeNull();
  }

  [Fact]
  public void LandANewLeadOnceTheCollectedTrickIsOnItsWayOut()
  {
    BenTakesTheTrickAtNoon();
    _next.Take();

    Follow(BenTookIt(), BenTookIt(lead: "QD"), at: 500);

    // Half the collecting is left at 1300 ms: 800 ms to wait, then the card's 400 ms flight.
    _next.Take()!.Tones.Should().Equal(new Tone(Sound.Card, Ms(1200)));
  }

  [Theory]
  [InlineData(1_300)]
  [InlineData(2_000)]
  public void LandALaterLeadAtOnce(int at)
  {
    BenTakesTheTrickAtNoon();
    _next.Take();

    Follow(BenTookIt(), BenTookIt(lead: "QD"), at);

    _next.Take()!.Tones.Should().Equal(new Tone(Sound.Card, Ms(400)));
  }

  [Theory]
  [InlineData(0, true)]
  [InlineData(1_499, true)]
  [InlineData(1_500, false)]
  public void KnowHowLongATrickIsBeingCollected(int at, bool collecting)
  {
    _next.Collecting(Noon).Should().BeFalse("no trick has been taken yet");

    BenTakesTheTrickAtNoon();

    _next.Collecting(Noon + Ms(at)).Should().Be(collecting);
  }
}
