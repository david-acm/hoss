using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Pages.Legal;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.FirstGame;

/// <summary>Who starts on the first game (the TapAndSee flag): a device with no remembered name or seat, and nobody else.</summary>
public sealed class NewPlayerShould : UiTest
{
  private void FlagOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.TapAndSee] = true });

  [Fact]
  public void StartOnTheFirstGame()
  {
    FlagOn();

    var cut = Render<Home>();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith("/learn"));
    cut.Find(".landing").ClassList.Should().Contain("settling", "the landing never flashes by");
  }

  [Fact]
  public void StayOnTheLandingPageWithTheFlagOff()
  {
    var cut = Render<Home>();

    Navigation.Uri.Should().Be("http://localhost/");
    cut.Find(".landing").ClassList.Should().NotContain("settling");
    cut.FindAll("[data-testid=learn-to-play]").Should().BeEmpty();
  }

  [Theory]
  [InlineData(PlayerMemory.NameKey, "Ann")]
  [InlineData("hoss-seat", """{"gameId":123456,"playerId":1,"name":"Ann","token":"t"}""")]
  public void NotBeSomeoneThisDeviceRemembers(string key, string kept)
  {
    FlagOn();
    JSInterop.Setup<string?>("localStorage.getItem", key).SetResult(kept);

    var cut = Render<Home>();

    Navigation.Uri.Should().Be("http://localhost/");
    cut.Find(".landing").ClassList.Should().NotContain("settling");
  }

  [Fact]
  public void NotBeSentBackAfterSayingTheyKnowHow()
  {
    FlagOn();
    Services.GetRequiredService<FirstVisit>().KnowsHow = true;

    var cut = Render<Home>();

    Navigation.Uri.Should().Be("http://localhost/");
    cut.Find("[data-testid=learn-to-play]").Click();   // the way back in, with no name asked
    Navigation.Uri.Should().EndWith("/learn");
  }

  [Fact]
  public void StartWhenTheAppsFlagsArriveAfterThePage()
  {
    var cut = Render<Home>();

    cut.InvokeAsync(FlagOn);

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith("/learn"));
  }

  [Fact]
  public void NotBePulledAwayFromANameBeingTyped()
  {
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input("Ann");

    cut.InvokeAsync(FlagOn);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=learn-to-play]").Should().HaveCount(1));
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void FindTheTimelineOnTheHowToPlayPageOnlyWithTheFlag(bool on)
  {
    if (on)
      FlagOn();

    Render<HowToPlay>().FindAll("[data-testid=timeline-watch]").Should().HaveCount(on ? 1 : 0);
  }
}
