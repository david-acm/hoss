using Hoss.Features.GetFeatures;
using Hoss.Ui.Components;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Text;

/// <summary>
/// The settings sheet's language row (owner): only with the Spanish flag on; English and Español, each written in its
/// own language; a tap switches the page at once. The sheet itself speaks the cascaded language.
/// </summary>
public sealed class SettingsLanguageShould : UiTest
{
  private UiLanguage Language => Services.GetRequiredService<UiLanguage>();

  private IRenderedComponent<SettingsSheet> Sheet(Words? words = null) =>
    Render<SettingsSheet>(p => p.Add(s => s.Open, true).AddCascadingValue(words ?? Words.English));

  [Fact]
  public void OfferNoLanguageWhileTheFlagIsOff()
  {
    Sheet().FindAll("[data-testid=switch-language]").Should().BeEmpty();
  }

  [Fact]
  public void OfferEnglishAndSpanishEachInItsOwnLanguage()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Spanish] = true });

    var row = Sheet().Find("[data-testid=switch-language]");

    row.GetAttribute("role").Should().Be("radiogroup");
    TextOf(row.QuerySelector(".row-title")!).Should().Be("Language");
    var en = row.QuerySelector("[data-testid=language-en]")!;
    var es = row.QuerySelector("[data-testid=language-es]")!;
    (TextOf(en), en.GetAttribute("lang"), en.GetAttribute("aria-checked")).Should().Be(("English", "en", "true"));
    (TextOf(es), es.GetAttribute("lang"), es.GetAttribute("aria-checked")).Should().Be(("Español", "es", "false"));
  }

  [Fact]
  public void PutTheLanguageLast()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Spanish] = true });

    Sheet().FindAll("[role=switch], [role=radiogroup]").Select(e => e.GetAttribute("data-testid")).Should()
      .Equal("switch-sound", "switch-vibration", "switch-music", "switch-guided", "switch-reactions", "switch-theme", "switch-language");
  }

  [Fact]
  public void SwitchToSpanishOnATap()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Spanish] = true });
    Language.Picked += picked => PickedLanguage = picked;
    var cut = Sheet();

    cut.Find("[data-testid=language-es]").Click();

    Language.Current.Should().Be(Hoss.Ui.Text.Language.Spanish);
    PickedLanguage.Should().Be(Hoss.Ui.Text.Language.Spanish, "a tap is the player's own pick, to be remembered");
  }

  private Language? PickedLanguage { get; set; }

  [Fact]
  public void SpeakSpanishWhenThePageDoes()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Spanish] = true });

    var cut = Sheet(Words.Spanish);

    TextOf(cut.Find("#settings-title")).Should().Be("AJUSTES");
    TextOf(cut.Find("[data-testid=switch-sound] .row-title")).Should().Be("Sonido");
    TextOf(cut.Find("[data-testid=switch-language] .row-title")).Should().Be("Idioma");
    TextOf(cut.Find("[data-testid=theme-wood]")).Should().Be("Mesa de madera");
    cut.Find("[data-testid=close-settings]").GetAttribute("aria-label").Should().Be("Cerrar ajustes");
  }
}
