using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Text;

/// <summary>
/// The table and its screens in Spanish, as the page given Words.Spanish draws them, one stage at a time (the English is
/// pinned by the existing page tests, which render with no language). Ana sits on seat 0.
/// </summary>
public sealed class SpanishTableShould : UiTest
{
  private const int Ana = 1;

  private static string S(Suit suit) => CardText.Symbol(suit);

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code).AddCascadingValue(Words.Spanish));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }

  [Fact]
  public void NameTheScoreAndItsButtons()
  {
    var cut = Open(AnasTurnToFollowSpades());

    TextOf(cut.Find("[data-testid=game-score] .caption")).Should().Be("MARCADOR · A 31");
    TextOf(cut.Find("[data-testid=game-score] .team.us")).Should().Be("NOSOTROS");
    TextOf(cut.Find("[data-testid=game-score] .team.them")).Should().Be("ELLOS");
    cut.Find("[data-testid=game-info]").GetAttribute("aria-label").Should().Be("Info de la partida");
    cut.Find("[data-testid=leave-game]").GetAttribute("aria-label").Should().Be("Salir de la partida");
  }

  [Fact]
  public void LayTheBidsOnTheFeltAndOfferThemOnThePad()
  {
    var cut = Open(AnasBidToBeatThree());

    TextOf(cut.Find("[data-testid=status]")).Should().Be("TU APUESTA");
    TextOf(cut.Find("[data-testid=status-detail]")).Should().Be("Supera 3");
    TextOf(cut.Find("[data-testid=bid-top] .value")).Should().Be("PASO");
    TextOf(cut.Find("[data-testid=bid-left] .bid-card .caption")).Should().Be("APUESTA");
    TextOf(cut.Find("[data-testid=bid-right] [data-testid=high-bid-tag]")).Should().Be("MAYOR");
    TextOf(cut.Find("[data-testid=bid-bottom] [data-testid=bid-next]")).Should().Be("TE TOCA");
    TextOf(cut.Find("[data-testid=bid-Pass]")).Should().Be("PASO");
    cut.Find("[data-testid=bid-Four]").GetAttribute("aria-label").Should().Be("Apostar 4");
    cut.Find("[data-testid=bid-pad]").GetAttribute("aria-label").Should().Be("Tu apuesta");
  }

  [Fact]
  public void NameTheNextBidderInTheirSpot()
  {
    var cut = Open(AnasBidToBeatThree() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] });

    TextOf(cut.Find("[data-testid=bid-right] [data-testid=bid-next]")).Should().Be("DEE SIGUE");
    TextOf(cut.Find("[data-testid=status]")).Should().Be("Esperando la apuesta de Dee");
  }

  [Fact]
  public void NameTheTwoStillToAnswerAHoss()
  {
    var cut = Open(Bidding(dealer: 3, current: 1, (0, Bid.Hoss), (2, Bid.Pass)) with { AskedSeats = [1, 3] });

    TextOf(cut.Find("[data-testid=status]")).Should().Be("Esperando las apuestas de Ben y Dee");
  }

  [Fact]
  public void OfferTheSuitsInSpanishWhenNamingTrump()
  {
    var game = Dealt(GameStage.SelectingTrump, dealer: 3, current: 0, "JS", "JC", "AS", "KS", "QS", "9H") with
    {
      Bids = [new(2, 1, Bid.Pass), new(3, 2, Bid.Pass), new(4, 3, Bid.Pass), new(1, 0, Bid.Three)],
      WinningBid = new BidView(1, 0, Bid.Three),
    };
    var cut = Open(game);

    TextOf(cut.Find("[data-testid=trump-title]")).Should().Be("ELIGE EL TRUMP");
    TextOf(cut.Find("[data-testid=trump-bid]")).Should().Be("GANASTE LA APUESTA: 3");
    TextOf(cut.Find("[data-testid=trump-suit-Spades] .name")).Should().Be("PICAS");
    TextOf(cut.Find("[data-testid=trump-suit-Clubs] .name")).Should().Be("TRÉBOLES");
    cut.Find("[data-testid=trump-suit-Hearts]").GetAttribute("aria-label").Should().Be("Trump corazones");
    TextOf(cut.Find("[data-testid=confirm-trump]")).Should().Be("CONFIRMAR");
  }

  [Fact]
  public void AskTheSwapInSpanish()
  {
    var cut = Open(HossSwap(["JS", "JC", "AS", "KS", "QS", "9H"]));

    TextOf(cut.Find("[data-testid=exchange-ask] .exchange-title")).Should().Be("¿CAMBIO CON CY?");
    TextOf(cut.Find("[data-testid=swap-ask]")).Should().Be("PÍDELE A CY EL MEJOR");
    TextOf(cut.Find("[data-testid=ask-other]")).Should().Be("Pedir otra cosa");
    TextOf(cut.Find("[data-testid=ask-skip]")).Should().Be("NO, GRACIAS · JUEGO MIS 6");
    TextOf(cut.Find("[data-testid=swap]")).Should().Be($"PIDE MEJOR {S(Suit.Spades)} Y DEJA UNA CARTA");
  }

  [Fact]
  public void AskThePartnerForTheCardInSpanish()
  {
    var cut = Open(HossSwap(["AH", "KS", "9S", "QD", "10C", "9C"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)), playerId: 3);

    TextOf(cut.Find("[data-testid=exchange-give] .asks-for")).Should().Be("ANA TE PIDE");
    TextOf(cut.Find("[data-testid=exchange-give] .exchange-title")).Should().Be("TU MEJOR");
    TextOf(cut.Find("[data-testid=give]")).Should().Be($"DALE K{S(Suit.Spades)} A ANA");
  }

  [Fact]
  public void PlayTheTrickInSpanish()
  {
    var cut = Open(AnasTurnToFollowSpades());

    TextOf(cut.Find("[data-testid=status]")).Should().Be("JUEGA UNA CARTA");
    TextOf(cut.Find("[data-testid=status-detail]")).Should().Be($"Dee va ganando con A{S(Suit.Spades)}");
    TextOf(cut.Find("[data-testid=play]")).Should().Be("JUGAR");
    TextOf(cut.Find("[data-testid=last-trick]")).Should().Be("ÚLTIMA");
    cut.Find("[data-testid=last-trick]").GetAttribute("aria-label").Should().Be("Ver la última mano");
    TextOf(cut.Find("[data-testid=table] [data-testid=tricks-line]")).Replace(" ", "").Should().Be("MANOSNOS0·ELLOS1·META4");
    cut.Find("[data-testid=card-KS]").GetAttribute("aria-label").Should().Be("Rey de picas, se puede jugar");
    cut.Find("[data-testid=card-JD] [data-testid=bar]").TextContent.Should().Be("I");
  }

  [Fact]
  public void FillTheSidePanelInSpanish()
  {
    var cut = Open(AnasTurnToFollowSpades());

    var panel = cut.Find("[data-testid=side-panel]");
    panel.QuerySelectorAll(".facts .caption").Select(TextOf).Should().Equal("RONDA", "REPARTE", "TRUMP", "MANO");
    TextOf(cut.Find("[data-testid=panel-trick]")).Should().Be("2 de 6");
    TextOf(cut.Find("[data-testid=panel-need]")).Should().Be("Tú y Cy necesitan 4 manos.");
    TextOf(cut.Find("[data-testid=panel-last-winner]")).Should().Be($"Ben ganó con A{S(Suit.Clubs)}");
  }

  [Fact]
  public void SummarizeTheHandInSpanish()
  {
    var cut = Open(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5, northSouth: 23, eastWest: 24));

    cut.Find("[data-testid=hand-summary]").GetAttribute("aria-label").Should().Be("Resultado de la ronda: ¡LO LOGRAMOS! +5");
    TextOf(cut.Find("[data-testid=summary-hand]")).Should().Be("RONDA 9");
    TextOf(cut.Find("[data-testid=summary-line]")).Should().Be($"Apostaste 4 {S(Suit.Hearts)} · ganaste 5");
    TextOf(cut.Find("[data-testid=summary-score-us]")).Should().Be("NOSOTROS 23 +5");
    TextOf(cut.Find("[data-testid=next-hand]")).Should().Be("CONTINUAR");
  }

  [Fact]
  public void CloseTheGameInSpanish()
  {
    var cut = Open(Won());

    TextOf(cut.Find("[data-testid=won-over]")).Should().Be("FIN DE LA PARTIDA · RONDA 10");
    TextOf(cut.Find("[data-testid=won-headline]")).Should().Be("¡GANAMOS!");
    TextOf(cut.Find("[data-testid=won-team]")).Should().Be("NOSOTROS · Ana y Cy");
    TextOf(cut.Find("[data-testid=play-again]")).Should().Be("JUGAR OTRA");
    TextOf(cut.Find("[data-testid=home]")).Should().Be("INICIO");
    TextOf(cut.Find("#history-title")).Should().Be("RONDA A RONDA");
  }

  [Fact]
  public void WordARefusedMoveInSpanish()
  {
    var cut = Open(AnasBidToBeatThree());
    Api.Reject(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/bids", nameof(BidTooLow));

    cut.Find("[data-testid=bid-Five]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=status]")).Should().Be("Apuesta más alto que la apuesta más alta."));
  }

  [Fact]
  public void OpenTheGameInfoInSpanish()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=game-info]").Click();

    var sheet = cut.Find("[data-testid=game-info-sheet]");
    TextOf(sheet.QuerySelector(".head h2")!).Should().Be("LA PARTIDA");
    TextOf(cut.Find("[data-testid=sheet-trump]")).Should().Be("Corazones");
    TextOf(cut.Find("[data-testid=how-hoss-works] .row-title")).Should().Be("Cómo se juega Hoss");
  }

  [Fact]
  public void TurnThePhoneUprightInSpanish()
  {
    var cut = Render<Hoss.Ui.Layout.RotateHint>(p => p.AddCascadingValue(Words.Spanish));

    TextOf(cut.Find(".rotate-title")).Should().Be("PON TU TELÉFONO DERECHO");
  }

  [Fact]
  public void CoachInSpanish()
  {
    var cut = Render<CoachBubble>(p => p
      .Add(b => b.Line, new CoachLine(CoachTip.Bidding, "APUESTAS", "Cada quien apuesta."))
      .AddCascadingValue(Words.Spanish));

    TextOf(cut.Find("[data-testid=coach-skip]")).Should().Be("SALTAR");
    TextOf(cut.Find("[data-testid=coach-ok]")).Should().Be("ENTENDIDO");
  }
}
