using Hoss.Ui.Layout;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Text;

/// <summary>
/// The reconnect card is rendered statically by the host, outside the circuit and the page's words, so it carries each
/// line in both languages (lang="en" and lang="es"); its CSS shows the one the page's lang attribute names, which
/// LanguageProvider keeps in step while the game runs.
/// </summary>
public sealed class SpanishReconnectShould : UiTest
{
  private string Say(IRenderedComponent<ReconnectModal> cut, string selector, string lang) =>
    cut.Find($"{selector} [lang={lang}]").TextContent;

  [Fact]
  public void Say_it_is_reconnecting_in_both_languages()
  {
    var cut = Render<ReconnectModal>();

    Say(cut, "[data-testid=reconnecting]", "en").Should().Be("RECONNECTING…");
    Say(cut, "[data-testid=reconnecting]", "es").Should().Be("RECONECTANDO…");
  }

  [Fact]
  public void Say_the_table_cannot_be_reached_in_both_languages()
  {
    var cut = Render<ReconnectModal>();

    Say(cut, "[data-testid=reconnect-failed]", "en").Should().Be("CAN'T REACH THE TABLE");
    Say(cut, "[data-testid=reconnect-failed]", "es").Should().Be("SIN CONEXIÓN CON LA MESA");
    Say(cut, "#components-reconnect-button", "es").Should().Be("REINTENTAR");
    Say(cut, "#components-resume-button", "es").Should().Be("CONTINUAR");
  }

  [Fact]
  public void Keep_one_countdown_for_both_languages()
  {
    var cut = Render<ReconnectModal>();

    cut.FindAll("#components-seconds-to-next-attempt").Should().ContainSingle("Blazor fills the one element with this id");
  }

  [Fact]
  public void Show_only_the_page_language()
  {
    var css = File.ReadAllText(Path.Combine(Repository.Root(), "src/Hoss.Ui/Layout/ReconnectModal.razor.css"));

    css.Should().Contain(".say[lang=\"es\"]").And.Contain(":root[lang|=\"es\"] .say[lang=\"en\"]");
  }
}
