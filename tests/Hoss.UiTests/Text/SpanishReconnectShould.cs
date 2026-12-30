using Hoss.Features.GetFeatures;
using Hoss.Ui.Layout;
using Hoss.Ui.Text;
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

  /// <summary>The server was asleep: the card tells what the app's waiting card does, from the first HTML.</summary>
  [Fact]
  public void Carry_every_waiting_line_in_both_languages_hidden_until_the_wait_is_long()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.WaitingMessages] = true });
    var cut = Render<ReconnectModal>();

    var lines = cut.FindAll("[data-testid=reconnect-waiting] [data-waiting-line]");
    lines.Should().HaveCount(Enum.GetValues<WaitingScene>().Length).And.OnlyContain(l => l.HasAttribute("hidden"));
    lines[0].QuerySelector("[lang=en]")!.TextContent.Should().Be("We're setting up the table...");
    lines[0].QuerySelector("[lang=es]")!.TextContent.Should().Be("Estamos poniendo la mesa...");
    lines.Select(l => l.QuerySelector("[data-scene]")!.GetAttribute("data-scene")).Should().OnlyHaveUniqueItems();
  }

  [Fact]
  public void Offer_the_websites_way_to_support_hoss_with_the_tip_jar_on()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.WaitingMessages] = true, [HossFeatures.TipJar] = true });

    var cut = Render<ReconnectModal>();

    cut.Find("[data-testid=reconnect-support]").GetAttribute("href").Should().Be("https://example.test/support");
    cut.Find("[data-testid=reconnect-waiting] .support-line [lang=en]").TextContent.Should().StartWith("This wait's on us.");
  }

  [Fact]
  public void Offer_no_way_to_tip_with_the_tip_jar_off()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.WaitingMessages] = true });

    Render<ReconnectModal>().FindAll("[data-testid=reconnect-support]").Should().BeEmpty();
  }

  [Fact]
  public void Keep_the_plain_card_with_the_waiting_messages_off()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });

    var cut = Render<ReconnectModal>();

    cut.FindAll("[data-waiting-line], [data-testid=reconnect-support]").Should().BeEmpty();
    cut.FindAll("[data-testid=reconnecting]").Should().ContainSingle();
  }

  /// <summary>The app must not lead to an outside payment link (issue 305), nor a page it opened in Safari.</summary>
  [Fact]
  public void Offer_no_way_to_tip_on_a_page_the_app_opened()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.WaitingMessages] = true, [HossFeatures.TipJar] = true });
    Navigation.NavigateTo("/privacy?from=ios");

    Render<ReconnectModal>().FindAll("[data-testid=reconnect-support]").Should().BeEmpty();
  }

  [Fact]
  public void Show_only_the_page_language()
  {
    var css = File.ReadAllText(Path.Join(Repository.Root(), "src/Hoss.Ui/Layout/ReconnectModal.razor.css"));

    css.Should().Contain(".say[lang=\"es\"]").And.Contain(":root[lang|=\"es\"] .say[lang=\"en\"]");
  }
}
