using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Layout;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Text;

/// <summary>
/// The page's language (Layout/LanguageProvider): English while the Spanish flag is off, whatever the device says; with
/// it on, the player's pick (hoss-settings), else the device's language; known before anything is painted, cascaded to
/// the page, the page's lang attribute kept in step, and only a player's own pick remembered.
/// </summary>
public sealed class LanguageProviderShould : UiTest
{
  private const string Module = "./_content/Hoss.Ui/hoss-language.js";
  private readonly BunitJSModuleInterop _module;

  public LanguageProviderShould()
  {
    _module = JSInterop.SetupModule(Module);
    _module.SetupVoid("mark", _ => true).SetVoidResult();
  }

  private void Device(params string[] languages) => _module.Setup<string[]?>("preferred").SetResult(languages);

  private void Stored(string? json) =>
    JSInterop.Setup<string?>("localStorage.getItem", SettingsMemory.StorageKey).SetResult(json);

  private void SpanishFlag(bool on) => Flags.Set(new Dictionary<string, bool> { [HossFeatures.Spanish] = on });

  private UiLanguage Language => Services.GetRequiredService<UiLanguage>();

  private IRenderedComponent<LanguageProvider> Page() =>
    Render<LanguageProvider>(p => p.AddChildContent<WordsProbe>());

  private IEnumerable<string?> Writes() =>
    JSInterop.Invocations.Where(i => i.Identifier == "localStorage.setItem").Select(i => i.Arguments[1] as string);

  private IEnumerable<string?> Marks() =>
    _module.Invocations.Where(i => i.Identifier == "mark").Select(i => i.Arguments[0] as string);

  [Fact]
  public void SpeakEnglishWhileTheFlagIsOffEvenOnASpanishDevice()
  {
    Device("es-MX");
    Stored("""{"language":"es"}""");

    var cut = Page();

    cut.Find("[data-testid=probe]").TextContent.Should().Be("SETTINGS");
    _module.Invocations.Should().BeEmpty("with the flag off the device's language is not even asked");
  }

  [Fact]
  public void SpeakTheDevicesLanguageWhenNothingWasPicked()
  {
    SpanishFlag(true);
    Device("es-MX", "en-US");
    Stored(null);

    var cut = Page();

    cut.WaitForAssertion(() => cut.Find("[data-testid=probe]").TextContent.Should().Be("AJUSTES"));
    cut.WaitForAssertion(() => Marks().Should().Equal("es"));
    Writes().Should().BeEmpty("a detected language is not a choice: nothing is stored");
  }

  [Fact]
  public void SpeakEnglishOnAnEnglishDevice()
  {
    SpanishFlag(true);
    Device("en-GB");
    Stored(null);

    var cut = Page();

    cut.Find("[data-testid=probe]").TextContent.Should().Be("SETTINGS");
    Marks().Should().BeEmpty("the page already says lang=en");
  }

  [Fact]
  public void KeepThePlayersPickOverTheDevice()
  {
    SpanishFlag(true);
    Device("es-MX");
    Stored("""{"sound":false,"language":"en"}""");

    var cut = Page();

    cut.Find("[data-testid=probe]").TextContent.Should().Be("SETTINGS");
  }

  [Fact]
  public void RememberAPickWithTheOtherSettings()
  {
    SpanishFlag(true);
    Device("en-US");
    Stored("""{"sound":false,"vibration":true}""");
    var cut = Page();

    cut.InvokeAsync(() => Language.Pick(Hoss.Ui.Text.Language.Spanish));

    cut.WaitForAssertion(() => cut.Find("[data-testid=probe]").TextContent.Should().Be("AJUSTES"));
    cut.WaitForAssertion(() => Writes().Should().Equal("""{"sound":false,"vibration":true,"language":"es"}"""));
    Marks().Should().Equal("es");
  }

  [Fact]
  public void GoBackToEnglishWhenTheFlagIsSwitchedOff()
  {
    SpanishFlag(true);
    Device("es-419");
    Stored(null);
    var cut = Page();
    cut.WaitForAssertion(() => cut.Find("[data-testid=probe]").TextContent.Should().Be("AJUSTES"));

    SpanishFlag(false);

    cut.WaitForAssertion(() => cut.Find("[data-testid=probe]").TextContent.Should().Be("SETTINGS"));
    cut.WaitForAssertion(() => Marks().Should().Equal("es", "en"));
  }

  [Fact]
  public void SpeakTheDevicesLanguageWhenTheFlagIsSwitchedOn()
  {
    Device("es-MX");
    Stored(null);
    var cut = Page();

    SpanishFlag(true);

    cut.WaitForAssertion(() => cut.Find("[data-testid=probe]").TextContent.Should().Be("AJUSTES"));
  }

  [Fact]
  public void SpeakEnglishWhenTheDeviceCannotBeAsked()
  {
    SpanishFlag(true);
    _module.Setup<string[]?>("preferred").SetException(new Microsoft.JSInterop.JSException("no navigator"));
    Stored(null);

    var cut = Page();

    cut.Find("[data-testid=probe]").TextContent.Should().Be("SETTINGS");
  }
}
