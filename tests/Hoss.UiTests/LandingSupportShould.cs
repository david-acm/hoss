using System.Net;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>The quiet "Support Hoss" link in the landing page footer (#362).</summary>
public sealed class LandingSupportShould : UiTest
{
  [Fact]
  public void HideFooterSupportLinkWhenTipJarIsOff()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = false });

    var cut = Render<Home>();

    cut.FindAll("[data-testid=support-hoss-landing]").Should().BeEmpty();
  }

  [Fact]
  public void HideFooterSupportLinkWhenTipsAreUnavailable()
  {
    Services.AddSingleton(new Tips());
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });

    var cut = Render<Home>();

    cut.FindAll("[data-testid=support-hoss-landing]").Should().BeEmpty();
  }

  [Fact]
  public void ShowFooterSupportLinkInEnglishAndSpanishWhenTipJarIsOnAndAvailable()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });

    var en = Render<Home>();
    TextOf(en.Find("[data-testid=support-hoss-landing]")).Should().Be("Support Hoss");

    var es = Render<Home>(p => p.AddCascadingValue(Words.Spanish));
    TextOf(es.Find("[data-testid=support-hoss-landing]")).Should().Be("Apoya a Hoss");
  }

  [Fact]
  public void KeepFooterSupportLinkVisibleForSupportersWithoutTouchingPromptStorage()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    JSInterop.Setup<string?>("localStorage.getItem", SupporterMemory.StorageKey).SetResult("true");

    var cut = Render<Home>();

    TextOf(cut.Find("[data-testid=support-hoss-landing]")).Should().Be("Support Hoss");
    JSInterop.Invocations.Should().NotContain(i =>
      (i.Identifier == "localStorage.getItem" || i.Identifier == "localStorage.setItem")
      && Equals(i.Arguments[0], "hoss-tip-prompt"));
  }

  [Fact]
  public void OpenSupportSheetAndSendUsageEventWhenFooterLinkIsTapped()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    Api.Reply(HttpMethod.Post, "/api/usage", HttpStatusCode.NoContent);

    var cut = Render<Home>();
    cut.Find("[data-testid=support-hoss-landing]").Click();

    cut.Find("[data-testid=support-sheet]").Should().NotBeNull();
    Api.Usage.Should().Equal(("TipSheetOpened", null));

    cut.Find("[data-testid=close-support]").Click();
    cut.FindAll("[data-testid=support-sheet]").Should().BeEmpty();
  }

  [Fact]
  public void OpenTheSupportSheetAgainAndReportItAgain()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    Api.Reply(HttpMethod.Post, "/api/usage", HttpStatusCode.NoContent);
    var cut = Render<Home>();
    cut.Find("[data-testid=support-hoss-landing]").Click();
    cut.Find("[data-testid=support-scrim]").Click();

    cut.Find("[data-testid=support-hoss-landing]").Click();

    cut.FindAll("[data-testid=support-sheet]").Should().ContainSingle();
    Api.Usage.Should().Equal(("TipSheetOpened", null), ("TipSheetOpened", null));
  }

  // Owner feedback on #373: the link stands out a little, a small heart in the theme's red before its words.
  [Fact]
  public void MarkTheFooterSupportLinkWithAHeart()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });

    var link = Render<Home>().Find("[data-testid=support-hoss-landing]");

    var heart = link.QuerySelector("[data-testid=support-heart]");
    heart.Should().NotBeNull();
    heart!.GetAttribute("aria-hidden").Should().Be("true");
  }

  // On a phone the link takes a row of its own, so the quiet links never wrap with a dot left hanging (#373).
  [Fact]
  public void KeepTheSupportLinkOutOfTheDottedRow()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true, [HossFeatures.Records] = true });

    var foot = Render<Home>().Find("footer.foot");

    var link = foot.QuerySelector("[data-testid=support-hoss-landing]")!;
    link.ClassList.Should().Contain("support-hoss-link");
    link.NextElementSibling!.ClassList.Should().Contain("support-dot", "its separator shows only where the foot is one row");
  }
}
