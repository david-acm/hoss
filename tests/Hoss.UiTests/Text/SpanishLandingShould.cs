using System.Text.Json;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Text;

/// <summary>
/// The landing page in Spanish, as a page given Words.Spanish draws it: the tagline, the tiles, the links, the strip back
/// to a game and the question before a new one (the English is pinned by LandingShould and ResumeGameShould). The logo's
/// "BID BIG. GO HOSS." stays English (owner).
/// </summary>
public sealed class SpanishLandingShould : UiTest
{
  private IRenderedComponent<Home> Landing() => Render<Home>(p => p.AddCascadingValue(Words.Spanish));

  private void Remembered() =>
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(JsonSerializer.Serialize(new RememberedSeat(Code, 1, "Ana", null), JsonSerializerOptions.Web));

  [Fact]
  public void InviteToPlayInSpanish()
  {
    var cut = Landing();

    TextOf(cut.Find(".tagline")).Should().Be("4 JUGADORES · 2 EQUIPOS · A 31");
    TextOf(cut.Find("[data-testid=play-friends] .tile-title")).Should().Be("JUGAR CON AMIGOS");
    TextOf(cut.Find("[data-testid=play-friends] .tile-sub")).Should().Be("Mesa nueva · con código");
    TextOf(cut.Find("[data-testid=play-bots] .tile-title")).Should().Be("JUGAR CON BOTS");
    TextOf(cut.Find("[data-testid=play-bots] .tile-sub")).Should().Be("Reparte ya · Fácil o Medio");
    cut.Find("input#name").GetAttribute("placeholder").Should().Be("Tu nombre");
    TextOf(cut.Find("label[for=name]")).Should().Be("Tu nombre");
  }

  /// <summary>The three levels alone: "Reparte ya · Fácil, Medio o Difícil" wrapped to two lines on neon at 390 wide.</summary>
  [Fact]
  public void NameHardAmongTheBotLevelsInSpanishWhenItIsOffered()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.HardBot] = true });

    var cut = Landing();

    TextOf(cut.Find("[data-testid=play-bots] .tile-sub")).Should().Be("Fácil, Medio o Difícil");
  }

  [Fact]
  public void AskForTheNameFirstInSpanish()
  {
    var cut = Landing();

    cut.Find("[data-testid=play-friends]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=name-first]")).Should().Be("Primero tu nombre"));
  }

  [Fact]
  public void AskForTheCodeInSpanish()
  {
    var cut = Landing();

    TextOf(cut.Find("label[for=code]")).Should().Be("¿TIENES UN CÓDIGO?");
    cut.Find("input#code").GetAttribute("placeholder").Should().Be("6 cifras · entras con la última");
  }

  [Fact]
  public void SayInSpanishThatThereIsNoSuchGame()
  {
    var cut = Landing();

    cut.Find("input#code").Input("999999");

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=code-error]")).Should().Be("No hay partida 999999. Revisa el código."));
  }

  [Fact]
  public void OfferTheLessonInSpanish()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.LearnMode] = true, [HossFeatures.Records] = true });

    var cut = Landing();

    TextOf(cut.Find("[data-testid=learn-to-play]")).Should().Be("¿Primera vez? APRENDE A JUGAR");
    TextOf(cut.Find("[data-testid=records-link]")).Should().Be("Récords");
  }

  [Fact]
  public void AskTheBotsLevelInSpanish()
  {
    var cut = Landing();
    cut.Find("input#name").Input("Ana");

    cut.Find("[data-testid=play-bots]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("#bot-level-title")).Should().Be("JUGAR CON BOTS"));
    TextOf(cut.Find(".sheet-line")).Should().Be("Tú y un bot de pareja contra dos bots.");
  }

  [Fact]
  public void OfferTheWayBackToAGameInSpanish()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    cut.Find("[data-testid=resume-strip]").GetAttribute("aria-label").Should().Be("Vuelve a tu partida");
    TextOf(cut.Find("[data-testid=resume-code]")).Should().Be($"PARTIDA {Code}");
    TextOf(cut.Find("[data-testid=resume-stage]")).Should().Be("Ronda 9 · jugando");
    TextOf(cut.Find("[data-testid=resume-score]")).Should().Be("NOSOTROS 18 · ELLOS 24");
    TextOf(cut.Find("[data-testid=resume-game]")).Should().Be("Continuar");
    cut.Find("[data-testid=forget-game]").GetAttribute("aria-label").Should().Be($"Olvidar la partida {Code}");
  }

  [Fact]
  public void AskBeforeANewGameInSpanish()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();
    var cut = Landing();
    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));

    cut.Find("[data-testid=play-friends]").Click();

    var ask = cut.WaitForElement("[data-testid=resume-ask]");
    ask.GetAttribute("aria-label").Should().Be($"Sigues en la partida {Code}");
    TextOf(cut.Find("[data-testid=resume-ask-title]")).Should().Be($"Sigues en la partida {Code}");
    TextOf(cut.Find("[data-testid=resume-ask-line]")).Should().Be("Tu asiento allá te espera; la nueva partida toma su lugar aquí.");
    TextOf(cut.Find("[data-testid=resume-ask-resume]")).Should().Be("CONTINUAR");
    TextOf(cut.Find("[data-testid=resume-ask-new]")).Should().Be("NUEVA");
  }

  [Fact]
  public void AskBeforeLeavingTheTableInSpanish()
  {
    var cut = Render<LeaveConfirm>(p => p.Add(c => c.Open, true).AddCascadingValue(Words.Spanish));

    TextOf(cut.Find("[data-testid=leave-confirm-text]")).Should()
      .Be("¿Salir de la partida? Alguien en la mesa puede darle tu asiento a un bot; puedes volver desde la página de inicio.");
    TextOf(cut.Find("[data-testid=leave-cancel]")).Should().Be("QUEDARME");
    TextOf(cut.Find("[data-testid=leave-confirm]")).Should().Be("SALIR");
    cut.Find("[data-testid=leave-confirm-box]").GetAttribute("aria-label").Should().Be("¿Salir de la partida?");
  }
}
