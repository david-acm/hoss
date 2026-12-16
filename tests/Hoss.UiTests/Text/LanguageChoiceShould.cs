using Hoss.Ui.Text;

namespace Hoss.UiTests.Text;

/// <summary>
/// Which language a page speaks (owner): with the Spanish flag off, English, whatever the device says; on, the language
/// the player picked in Settings, else the device's own (any <c>es-*</c> is Spanish, anything else English).
/// </summary>
public sealed class LanguageChoiceShould
{
  [Theory]
  [InlineData("es")]
  [InlineData("es-MX")]
  [InlineData("es-419")]
  [InlineData("ES-es")]
  public void SpeakSpanishOnADeviceThatPrefersIt(string preferred)
  {
    LanguageChoice.For(flagOn: true, picked: null, preferred: [preferred]).Should().Be(Language.Spanish);
  }

  [Theory]
  [InlineData("en-US")]
  [InlineData("fr")]
  [InlineData("pt-BR")]
  [InlineData("est")]
  public void SpeakEnglishOnAnyOtherDevice(string preferred)
  {
    LanguageChoice.For(flagOn: true, picked: null, preferred: [preferred]).Should().Be(Language.English);
  }

  [Fact]
  public void GoByTheDevicesFirstChoice()
  {
    LanguageChoice.For(true, null, ["en-GB", "es-MX"]).Should().Be(Language.English);
    LanguageChoice.For(true, null, ["es-MX", "en-GB"]).Should().Be(Language.Spanish);
  }

  [Fact]
  public void SpeakEnglishWhenTheDeviceSaysNothing()
  {
    LanguageChoice.For(true, null, []).Should().Be(Language.English);
  }

  [Theory]
  [InlineData("en", "es-MX", Language.English)]
  [InlineData("es", "en-US", Language.Spanish)]
  public void KeepThePlayersPickOverTheDevice(string picked, string preferred, Language expected)
  {
    LanguageChoice.For(true, picked, [preferred]).Should().Be(expected);
  }

  [Fact]
  public void IgnoreAPickThisBuildDoesNotKnow()
  {
    LanguageChoice.For(true, "klingon", ["es-MX"]).Should().Be(Language.Spanish);
  }

  [Theory]
  [InlineData(null, "es-MX")]
  [InlineData("es", "es-MX")]
  public void SpeakEnglishWhileTheFlagIsOff(string? picked, string preferred)
  {
    LanguageChoice.For(flagOn: false, picked, [preferred]).Should().Be(Language.English);
  }
}
