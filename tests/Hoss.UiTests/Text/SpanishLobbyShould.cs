using Hoss.Domain;
using Hoss.Ui.Components;
using Hoss.Ui.Layout;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Text;

/// <summary>
/// The lobby and the chrome around it in Spanish, as a page given Words.Spanish draws them (the English words are pinned
/// by the existing tests, which render with no language and so in English). Each check is one line a player reads.
/// </summary>
public sealed class SpanishLobbyShould : UiTest
{
  private const int Code = 4242;

  private IRenderedComponent<Lobby> Open(int? playerId = null)
  {
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}?playerId={id}" : $"/games/{Code}");
    return Render<Lobby>(p => p.Add(l => l.GameId, Code).AddCascadingValue(Words.Spanish));
  }

  [Fact]
  public void NameTheLobbyAndItsCode()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1), Player(3, "Carol", 2));

    var cut = Open();

    cut.WaitForAssertion(() => TextOf(cut.Find(".lobby-header h1")).Should().Be("SALA"));
    TextOf(cut.Find(".code-panel .caption")).Should().Be("CÓDIGO · COMPÁRTELO CON 3 AMIGOS");
    cut.Find(".lobby-header .back").GetAttribute("aria-label").Should().Be("Salir de la sala");
    TextOf(cut.Find("[data-testid=status]")).Should().Be("Esperando jugadores · 3/4");
  }

  [Fact]
  public void NameTheTeamsAndTheirSeatsBeforeTheViewerSits()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Carol", 2));

    var cut = Open();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=team-NorthSouth] [data-testid=team-name]")).Should().Be("EQUIPO ALICE Y CAROL"));
    TextOf(cut.Find("[data-testid=team-EastWest] [data-testid=team-name]")).Should().Be("EQUIPO LIBRE");
    TextOf(cut.Find("[data-testid=team-EastWest] [data-testid=seat-1]")).Should().Be("Asiento libre");
    TextOf(cut.Find("[data-testid=team-NorthSouth] [data-testid=ready-chip]")).Should().Be("Por confirmar");
    TextOf(cut.Find("label[for=lobby-name]")).Should().Be("TU NOMBRE");
    TextOf(cut.Find("[data-testid=join-EastWest]")).Should().Be("Unirme");
  }

  [Fact]
  public void NameUsAndThemOnceSeated()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1));

    var cut = Open(playerId: 1);

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=team-NorthSouth] [data-testid=team-name]")).Should().Be("NOSOTROS"));
    TextOf(cut.Find("[data-testid=team-EastWest] [data-testid=team-name]")).Should().Be("ELLOS");
    TextOf(cut.Find("[data-testid=seat-0] .player-name")).Should().Be("Alice (tú)");
    TextOf(cut.Find("[data-testid=ready]")).Should().Be("¡A jugar!");
    cut.Find("[data-testid=add-bot-EastWest]").GetAttribute("aria-label").Should().Be("Agregar un bot al otro equipo");
  }

  [Fact]
  public void SayTheTableIsReadyWhenEveryoneIs()
  {
    Api.Game = Game(Code, Player(1, "A", 0, ready: true), Player(2, "B", 1, ready: true), Player(3, "C", 2, ready: true), Player(4, "D", 3, ready: false));

    var cut = Open();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=status]")).Should().Be("Esperando que todos confirmen · 3/4"));
  }

  [Fact]
  public void AskTheBotsLevelInSpanish()
  {
    var cut = Render<BotLevelSheet>(p => p
      .Add(s => s.Title, Words.Spanish.Bots.AddTitle)
      .Add(s => s.Line, Words.Spanish.Bots.AddLine(true))
      .Add(s => s.ShowHard, true)
      .AddCascadingValue(Words.Spanish));

    cut.WaitForAssertion(() => cut.FindAll(".level-name").Select(TextOf).Should().Equal("FÁCIL", "MEDIO", "DIFÍCIL"));
    TextOf(cut.Find(".sheet-title")).Should().Be("AGREGAR UN BOT");
    TextOf(cut.Find(".sheet-line")).Should().Be("Se sienta con NOSOTROS · listo al instante.");
    cut.FindAll(".level-words").Select(TextOf).Should().Equal(
      "Bots tranquilos · ideales para aprender", "Apuestan y juegan con calma", "Cuentan cada carta · juegan para ganar");
    cut.Find("[data-testid=bot-level-close]").GetAttribute("aria-label").Should().Be("Cerrar");
    cut.FindAll("[data-testid=bot-marker]")[0].GetAttribute("aria-label").Should().Be("Bot fácil");
  }

  [Fact]
  public void SpellABotsLevelInTheLobby()
  {
    var cut = Render<BotMarker>(p => p.Add(m => m.Level, BotLevel.Medium).Add(m => m.ShowLevel, true).AddCascadingValue(Words.Spanish));

    TextOf(cut.Find(".level")).Should().Be("MEDIO");
    cut.Find("[data-testid=bot-marker]").GetAttribute("aria-label").Should().Be("Bot medio");
  }

  [Fact]
  public void SuggestACallBeforeTheInvite()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));

    var cut = Open(1);

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=call-first]")).Should().Be("¿Quieres charlar? Llama primero y luego invita."));
  }

  [Fact]
  public void OfferToCopyTheLinkInSpanish()
  {
    JSInterop.SetupModule("./_content/Hoss.Ui/Components/InviteLinks/InviteLinks.razor.js").Setup<bool>("canShare").SetResult(true);

    var cut = Render<InviteLinks>(p => p.Add(i => i.GameId, Code).AddCascadingValue(Words.Spanish));

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=invite]")).Should().Be("INVITAR"));
    TextOf(cut.Find("[data-testid=copy-link]")).Should().Be("COPIAR ENLACE");
  }

  [Fact]
  public void NameTheCornersButtonsInSpanish()
  {
    JSInterop.SetupModule("./_content/Hoss.Ui/Layout/FeedbackButton.razor.js");

    var cut = Render<CornerBar>(p => p.AddCascadingValue(Words.Spanish));

    cut.Find("[data-testid=sound-button]").GetAttribute("aria-label").Should().Be("Sonido");
    cut.Find("[data-testid=sound-button]").GetAttribute("title").Should().Be("Sonido activado: toca para silenciar todo");
    cut.Find("[data-testid=settings-button]").GetAttribute("aria-label").Should().Be("Ajustes");
    cut.Find("[data-testid=feedback-button]").GetAttribute("aria-label").Should().Be("Enviar comentarios");
  }

  [Fact]
  public void AskForFeedbackInSpanish()
  {
    JSInterop.SetupModule("./_content/Hoss.Ui/Layout/FeedbackButton.razor.js");
    var cut = Render<FeedbackButton>(p => p.AddCascadingValue(Words.Spanish));

    cut.Find("[data-testid=feedback-button]").Click();

    TextOf(cut.Find("#feedback-title")).Should().Be("ENVIAR COMENTARIOS");
    cut.FindAll("[role=radio]").Select(TextOf).Should().Equal("ERROR", "IDEA", "OTRO");
    TextOf(cut.Find("label[for=feedback-message]")).Should().Be("¿QUÉ PASÓ, O QUÉ TE GUSTARÍA?");
    TextOf(cut.Find("[data-testid=feedback-cancel]")).Should().Be("CANCELAR");
    TextOf(cut.Find("[data-testid=feedback-send]")).Should().Be("ENVIAR");
  }

  [Fact]
  public void AskBeforeLeavingAGameInSpanish()
  {
    var cut = Render<LeaveGuard>(p => p.Add(g => g.Active, true).Add(g => g.GameId, Code).AddCascadingValue(Words.Spanish));

    cut.InvokeAsync(() => Navigation.NavigateTo("/"));

    cut.WaitForAssertion(() => TextOf(cut.Find("#leave-title")).Should().Be("¿Salir de la partida?"));
    TextOf(cut.Find("#leave-line")).Should().Be("Puedes volver desde la página de inicio.");
    TextOf(cut.Find("[data-testid=leave-guard-stay]")).Should().Be("QUEDARME");
    TextOf(cut.Find("[data-testid=leave-guard-confirm]")).Should().Be("SALIR");
  }

  [Fact]
  public void LinkToThePrivacyAndSupportPagesInSpanish()
  {
    var cut = Render<LegalLinks>(p => p.AddCascadingValue(Words.Spanish));

    cut.FindAll("a").Select(TextOf).Should().Equal("Privacidad", "Ayuda");
    cut.Find("nav").GetAttribute("aria-label").Should().Be("Acerca de Hoss");
  }
}
