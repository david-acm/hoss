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

  /// <summary>Someone who left the lesson early has a name by then: they come back to it, until they finish it or say they know how.</summary>
  [Theory]
  [InlineData("""{"done":["trick"],"back":true}""", true)]
  [InlineData("""{"done":["trick"],"back":false}""", false)]
  [InlineData("""{"done":["trick","trump","bid","set","hoss"],"back":true}""", false)]
  public void ComeBackToTheLessonTheyLeftEarly(string place, bool there)
  {
    FlagOn();
    JSInterop.Setup<string?>("localStorage.getItem", PlayerMemory.NameKey).SetResult("Ann");
    JSInterop.Setup<string?>("localStorage.getItem", LessonMemory.StorageKey).SetResult(place);

    Render<Home>();

    Navigation.Uri.Should().Be(there ? "http://localhost/learn" : "http://localhost/");
  }

  /// <summary>They started the lesson, then took a seat at a friend's table: they play now, so the next visit opens the landing page.</summary>
  [Theory]
  [InlineData("""{"done":["trick"],"back":true}""", true)]
  [InlineData("""{"done":["trick"],"back":false}""", false)]
  [InlineData(null, false)]
  public async Task StopBeingNewOnceTheyTakeASeat(string? place, bool written)
  {
    JSInterop.Setup<string?>("localStorage.getItem", LessonMemory.StorageKey).SetResult(place);

    await Services.GetRequiredService<SeatMemory>().RememberAsync(123456, 1, "Ann", "t");

    var writes = JSInterop.Invocations["localStorage.setItem"].Where(i => Equals(i.Arguments[0], LessonMemory.StorageKey)).Select(i => (string)i.Arguments[1]!);
    writes.Where(w => w.Contains("trick") && w.Contains("\"back\":false")).Should().HaveCount(written ? 1 : 0);
    writes.Should().HaveCount(written ? 1 : 0);
  }

  [Theory]
  [InlineData("""{"done":["trick","trump"]}""", "2 of 5 missions done", "KEEP LEARNING")]
  [InlineData("""{"done":["trick","trump","bid","set","hoss"]}""", "New to Hoss?", "LEARN TO PLAY")]
  [InlineData(null, "New to Hoss?", "LEARN TO PLAY")]
  public void SayHowFarTheLessonIs(string? place, string sofar, string action)
  {
    FlagOn();
    JSInterop.Setup<string?>("localStorage.getItem", PlayerMemory.NameKey).SetResult("Ann");
    JSInterop.Setup<string?>("localStorage.getItem", LessonMemory.StorageKey).SetResult(place);

    var cut = Render<Home>();

    TextOf(cut.Find("[data-testid=learn-to-play]")).Should().Be($"{sofar} {action}");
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
