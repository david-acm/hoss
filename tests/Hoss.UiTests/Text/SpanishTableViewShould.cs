using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Text;

/// <summary>
/// The table's lines in Spanish, as the pure classes word them from a <see cref="TableView"/> given Words.Spanish (the
/// English lines are pinned by the existing TableView, HandSummary, HistoryTable, DealReview and Coach tests). Ana sits
/// on seat 0 in every table.
/// </summary>
public sealed class SpanishTableViewShould
{
  private const int Ana = 1;

  private static string S(Suit suit) => CardText.Symbol(suit);

  private static TableView View(GameResponse game, int? playerId = Ana) => TableView.For(game, playerId, Words.Spanish);

  [Fact]
  public void AskForYourBidAndSayWhatItMustBeat()
  {
    var view = View(AnasBidToBeatThree());

    view.Status.Line.Should().Be("TU APUESTA");
    view.Status.Detail.Should().Be("Supera 3");
    view.BidSlots.Single(s => s.Next is not null).Next.Should().Be("TE TOCA");
  }

  [Fact]
  public void NameWhoTheTableWaitsFor()
  {
    var view = View(AnasBidToBeatThree() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] });

    view.Status.Line.Should().Be("Esperando la apuesta de Dee");
    view.BidSlots.Single(s => s.Next is not null).Next.Should().Be("DEE SIGUE");
    view.BidSlots.Single(s => s.Seat == 2).Bid.Should().Be("PASO");
  }

  [Fact]
  public void TellYouToPlayAndWhoIsWinningTheTrick()
  {
    var view = View(AnasTurnToFollowSpades());

    view.Status.Line.Should().Be("JUEGA UNA CARTA");
    view.Status.Detail.Should().Be($"Dee va ganando con A{S(Suit.Spades)}");
    view.FollowHint.Should().Be($"Sigue el {S(Suit.Spades)}");
    view.Need.Should().Be("META 4");
    view.NeedSentence.Should().Be("Tú y Cy necesitan 4 manos.");
    view.LastTrickWinner.Should().Be($"Ben ganó con A{S(Suit.Clubs)}");
    view.WinningBidTag(0).Should().Be("apuesta 4");
  }

  [Fact]
  public void SayTheirTargetFromTheOtherSide()
  {
    var view = View(AnasTurnToFollowSpades(), playerId: 2);

    view.Need.Should().Be("SU META 4");
    view.NeedSentence.Should().Be("Ana y Cy necesitan 4 manos.");
  }

  [Fact]
  public void WordTheSwapForTheLonePlayerAndTheirPartner()
  {
    var ana = View(HossSwap(["JS", "JC", "AS", "KS", "QS", "9H"]));
    ana.Status.Line.Should().Be("DEJA UNA CARTA");
    ana.Swap.Title.Should().Be("JUEGAS SIN PAREJA");

    var cy = View(HossSwap(["AH", "KS", "9S", "QD", "10C", "9C"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)), playerId: 3);
    cy.Status.Line.Should().Be("DALE UNA CARTA A ANA");
    cy.Swap.AskTag.Should().Be($"MEJOR {S(Suit.Spades)}");

    var ben = View(HossSwap([], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)), playerId: 2);
    ben.Swap.Title.Should().Be("ANA JUEGA SIN PAREJA");
    ben.Swap.Line.Should().Be($"Le pidió a Cy el mejor {S(Suit.Spades)}");
  }

  [Fact]
  public void SummarizeTheHandWeMade()
  {
    var summary = HandSummary.For(View(Scored()))!;

    summary.Headline.Should().Be("¡LO LOGRAMOS!");
    summary.Line.Should().Be("Apostaste 4 · ganaste 5");
    summary.TrumpLine.Should().Be($"Apostaste 4 {S(Suit.Hearts)} · ganaste 5");
  }

  [Fact]
  public void SummarizeTheirHossThatWeStopped()
  {
    var summary = HandSummary.For(View(Scored(bidder: 1, bid: Bid.Hoss, taken: 1, points: -12, lone: 1, played: 2)))!;

    summary.Headline.Should().Be("¡LOS HUNDIMOS!");
    summary.Line.Should().Be("Hoss de Ben · ganó 1 de 2");
  }

  [Theory]
  [InlineData(Team.NorthSouth, "GANAMOS LA PARTIDA")]
  [InlineData(Team.EastWest, "GANARON ELLOS")]
  public void SayWhoWonTheGame(Team winner, string line) => View(Won(winner)).Status.Line.Should().Be(line);

  [Fact]
  public void ListTheGameHandByHand()
  {
    var table = HistoryTable.For(View(Won()));

    table.Earlier!.Label.Should().Be("4 rondas anteriores");
    table.Rows.Select(r => r.Contract).Should().Equal(
      "Hoss, 6 de 6", "Hoss, 6 de 6", "Apuesta 5, 5 manos", "Apuesta 4, 4 manos", "Apuesta 4, 5 manos", "Hoss, 6 de 6");
  }

  [Fact]
  public void ShowTheHandsAsDealt()
  {
    var review = DealReview.For(View(SeeTheHands()))!;

    review.Rows.Single(r => r.Seat == 0).Tags.Should().Equal("APUESTA 4");
    review.Rows.Single(r => r.Seat == 2).Tags.Should().Equal("REPARTIÓ");
    review.Rows.Single(r => r.Seat == 0).Name.Should().Be("Tú");
  }

  [Fact]
  public void MarkTheBarsDerechoAndIzquierdo()
  {
    CardText.Bar(Card.Parse("JS"), Suit.Spades, Words.Spanish.Table).Should().Be("D", "the right bar: derecho");
    CardText.Bar(Card.Parse("JC"), Suit.Spades, Words.Spanish.Table).Should().Be("I", "the left bar: izquierdo");
    CardText.Bar(Card.Parse("JS"), Suit.Spades, Words.English.Table).Should().Be("R");
  }

  [Fact]
  public void HintAtYourBidInSpanish() =>
    BidHint.For(new Advice(AdviceReason.WhatYouCanMake) { Bid = Bid.Four, Trump = Suit.Spades, Tricks = 4 }, Words.Spanish)
      .Should().Be($"≈ 4 manos si {S(Suit.Spades)} es trump");

  [Fact]
  public void CoachTheFirstStepInSpanish()
  {
    var view = View(Dealt(GameStage.ReadyToDeal, dealer: 0));

    var line = Coach.Next(view, new HashSet<CoachTip>())!;

    line.Title.Should().Be("TU MESA");
    line.Text.Should().Be("Cy está frente a ti: es tu pareja. Ben y Dee son el otro equipo.");
    line.Note.Should().Be("Repartes primero.");
    line.Button.Should().Be("ENTENDIDO");
  }

  [Fact]
  public void CoachYourLeadInSpanish()
  {
    var view = View(Playing(["AC", "9H", "10D"], current: 0, leader: 0, plays: [], trump: Suit.Spades)
      with { Advice = new Advice(AdviceReason.LeadBoss) { Card = Card.Parse("AC") } });

    var line = Coach.Next(view, Enum.GetValues<CoachTip>().Where(t => t != CoachTip.Lead).ToHashSet())!;

    line.Title.Should().Be("TU SALIDA");
    line.Text.Should().Be($"Sales tú. Prueba A{S(Suit.Clubs)}: nadie más tiene una carta de su palo que le gane.");
  }

  [Fact]
  public void CoachTakingTheTrickFromYourPartnerInSpanish()
  {
    var view = View(Playing(["KS", "QS", "AH"], current: 0, leader: 2, plays: [(2, "10S"), (3, "9S")], trump: Suit.Spades)
      with { Advice = new Advice(AdviceReason.OvertakePartner) { Card = Card.Parse("KS"), NextOpponent = new Seat(1) } });

    var line = Coach.Next(view, Enum.GetValues<CoachTip>().Where(t => t != CoachTip.Follow).ToHashSet())!;

    line.Title.Should().Be("SIGUE EL PALO");
    line.Text.Should().Be($"Salió {S(Suit.Spades)}, así que juega {S(Suit.Spades)}. Cy va ganando, pero Ben juega después de ti: gánala con K{S(Suit.Spades)} para asegurarla.");
  }
}
