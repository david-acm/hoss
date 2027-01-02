using Hoss.Features.SubmitFeedback;
using Hoss.Ui;
using Hoss.Ui.Pages.Legal;
using Hoss.Ui.Records;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The privacy policy at <c>/privacy</c>: written from what the code collects (docs/privacy-inventory.md), with every
/// fact only the owner can give marked as a placeholder, and a draft notice while any is missing.
/// </summary>
public sealed class PrivacyShould : UiTest
{
  [Fact]
  public void NoLongerSayItIsADraftOnceEveryOwnerFactIsGiven()
  {
    Render<Privacy>().FindAll("[data-testid=privacy-draft]").Should().BeEmpty();
  }

  [Fact]
  public void SayAQuickReactionIsSentToTheTableAndNotKept()
  {
    var said = TextOf(Render<Privacy>().Find("[data-testid=privacy-quick-reactions]"));

    said.Should().Contain("sent to the table").And.Contain("keeps nothing").And.Contain("not stored");
  }

  /// <summary>The iOS app takes optional tips (the TipJar flag), so what is not sold is the player's data.</summary>
  [Fact]
  public void SayDataIsNotSoldAndAppleHandlesOptionalTips()
  {
    var intro = TextOf(Render<Privacy>().Find("[data-testid=privacy-intro]"));

    intro.Should().NotContain("nothing is sold").And.Contain("we don't sell your data")
      .And.Contain("Tips in the iOS app are optional, and Apple handles the payment");
  }

  [Fact]
  public void HaveEveryOwnerFactGiven()
  {
    OwnerDetails.Missing.Should().BeEmpty();
  }

  [Fact]
  public void MarkEveryMissingOwnerFactWhereItIsUsed()
  {
    var placeholders = Render<Privacy>().FindAll("[data-testid=owner-placeholder]").Select(TextOf).ToList();

    foreach (var label in OwnerDetails.Missing)
      placeholders.Should().Contain(p => p.Contains(label), $"the page must show where the {label} goes");
  }

  [Theory]
  [InlineData("privacy-who")]
  [InlineData("privacy-names")]
  [InlineData("privacy-seat")]
  [InlineData("privacy-games")]
  [InlineData("privacy-feedback")]
  [InlineData("privacy-device")]
  [InlineData("privacy-cookies")]
  [InlineData("privacy-telemetry")]
  [InlineData("privacy-third-parties")]
  [InlineData("privacy-not-collected")]
  [InlineData("privacy-retention")]
  [InlineData("privacy-rights")]
  [InlineData("privacy-children")]
  [InlineData("privacy-app")]
  [InlineData("privacy-changes")]
  public void CoverEachPartOfTheInventory(string section)
  {
    TextOf(Render<Privacy>().Find($"[data-testid={section}]")).Should().NotBeEmpty();
  }

  [Fact]
  public void ListEveryFieldAFeedbackSubmissionCarries()
  {
    var feedback = Render<Privacy>().Find("[data-testid=privacy-feedback]");
    var listed = feedback.QuerySelectorAll("[data-field]").Select(e => e.GetAttribute("data-field")).ToList();

    var fields = typeof(SubmitFeedback).GetConstructors().Single().GetParameters().Select(p => char.ToUpperInvariant(p.Name![0]) + p.Name[1..]);
    listed.Should().BeEquivalentTo(fields, "a new feedback field must be declared on the privacy page");
    TextOf(feedback).Should().Contain("never written to our logs");
  }

  [Fact]
  public void NameEveryKeyItKeepsInTheBrowser()
  {
    var keys = Render<Privacy>().Find("[data-testid=privacy-device]").QuerySelectorAll("[data-key]").Select(e => e.GetAttribute("data-key"));

    keys.Should().BeEquivalentTo([SeatMemory.StorageKey, BotLevelMemory.StorageKey, LessonMemory.StorageKey, SettingsMemory.StorageKey, WhatsNewMemory.StorageKey, ReactionHintMemory.StorageKey, FeatureMemory.StorageKey, AppVersionMemory.StorageKey, RecordMemory.StorageKey, HossThemeProvider.StorageKey, PlayerMemory.NameKey, PlayerMemory.WayInKey, PlayerMemory.DeviceKey, SupporterMemory.StorageKey, TipPromptMemory.StorageKey, ReviewAsk.StorageKey, "hoss-inbox-key", "hoss-recover"]);
  }

  [Fact]
  public void SayTheNameIsKeptToFillTheFieldNextTime()
  {
    var item = Render<Privacy>().Find($"[data-key={PlayerMemory.NameKey}]").ParentElement!;

    TextOf(item).Should().Contain("name you last played under").And.Contain("only on this device");
  }

  [Fact]
  public void SayTheWayInIsOneWordSentOnceAVisit()
  {
    var item = Render<Privacy>().Find($"[data-key={PlayerMemory.WayInKey}]").ParentElement!;

    TextOf(item).Should().Contain("bots, friends or joined").And.Contain("once a visit");
  }

  [Fact]
  public void SayTheDeviceIdIsRandomSentForCountingAndHowToClearIt()
  {
    var item = TextOf(Render<Privacy>().Find($"[data-key={PlayerMemory.DeviceKey}]").ParentElement!);

    item.Should().Contain("random").And.Contain("not made from anything about you").And.Contain("count")
      .And.Contain("Clearing this site's data");
    item.Should().Contain("does not contain your name").And.Contain("the two can be connected")
      .And.NotContain("not tied to your name", "the App Store label says the device id is linked");
  }

  [Fact]
  public void SayTheDiagnosticsCarryTheDeviceId()
  {
    var visit = TextOf(Render<Privacy>().Find("[data-testid=privacy-visit]"));

    visit.Should().Contain("device id").And.Contain("how many different devices");
    visit.Should().Contain("not stored with your feedback").And.Contain("feedback was sent carries it")
      .And.NotContain("never with your feedback", "the feedback line's request carries the device");
  }

  [Fact]
  public void NameTheWaysInTheUsageEventsReport()
  {
    var visit = TextOf(Render<Privacy>().Find("[data-testid=privacy-visit]"));

    visit.Should().Contain("joined by typing a code").And.Contain("invite link").And.Contain("iOS app")
      .And.Contain("how this device came in last time");
  }

  [Fact]
  public void NameTheRatingPromptAndTheFamilyTableInTheUsageEvents()
  {
    var visit = TextOf(Render<Privacy>().Find("[data-testid=privacy-visit]"));

    visit.Should().Contain("App Store rating").And.Contain("Play with your family");
  }

  [Fact]
  public void SayTheRecordStaysOnThisDeviceAndHowToClearIt()
  {
    var item = Render<Privacy>().Find($"[data-key={RecordMemory.StorageKey}]").ParentElement!;

    TextOf(item).Should().Contain("only on this device").And.Contain("never sent").And.Contain("Records");
  }

  [Fact]
  public void SayTheReactionHintKeyHoldsNothingAboutYou()
  {
    var item = Render<Privacy>().Find($"[data-key={ReactionHintMemory.StorageKey}]").ParentElement!;

    TextOf(item).Should().Contain("once").And.Contain("nothing about you");
  }

  [Fact]
  public void SayOnlyTheAppKeepsTheFeatureFlags()
  {
    var item = Render<Privacy>().Find($"[data-key={FeatureMemory.StorageKey}]").ParentElement!;

    TextOf(item).Should().Contain("only the iOS app").And.Contain("nothing about you");
  }

  [Fact]
  public void SayTheSettingsKeyRemembersSoundVibrationAndMusic()
  {
    var item = Render<Privacy>().Find($"[data-key={SettingsMemory.StorageKey}]").ParentElement!;

    TextOf(item).Should().Contain("Sound").And.Contain("Vibration").And.Contain("Music");
  }

  [Fact]
  public void SayTheSettingsKeyRemembersALanguageOnlyOncePicked()
  {
    var item = Render<Privacy>().Find($"[data-key={SettingsMemory.StorageKey}]").ParentElement!;

    TextOf(item).Should().Contain("language you picked").And.Contain("never sent");
  }

  [Fact]
  public void SayTheMusicComesFromHossItself()
  {
    TextOf(Render<Privacy>().Find("[data-testid=privacy-third-parties]")).Should().Contain("music is served by Hoss itself");
  }

  [Fact]
  public void SayTheServerKeepsOnlyAHashOfASeatToken()
  {
    TextOf(Render<Privacy>().Find("[data-testid=privacy-seat]")).Should().Contain("SHA-256");
  }

  [Fact]
  public void SayDiagnosticsNeverCarryAPlayersName()
  {
    var telemetry = TextOf(Render<Privacy>().Find("[data-testid=privacy-telemetry]"));

    telemetry.Should().Contain("Application Insights").And.Contain("never your name");
  }

  [Fact]
  public void SayFeedbackCarriesTheVisitButNeverTheNameOrSeat()
  {
    var feedback = TextOf(Render<Privacy>().Find("[data-testid=privacy-feedback]"));

    feedback.Should().Contain("Your name and seat are not sent with it").And.Contain("random visit id")
      .And.Contain("reference number and the random visit and device ids");
  }

  [Fact]
  public void SayDiagnosticsUseARandomVisitIdKeptThirtyDays()
  {
    var telemetry = TextOf(Render<Privacy>().Find("[data-testid=privacy-telemetry]"));

    telemetry.Should().Contain("random visit id").And.Contain("new each time").And.Contain("30 days");
  }

  [Fact]
  public void SayTheGameAndUsageEventsAreKeptNinetyDaysForTheLaunchScorecard()
  {
    // workload.bicep keeps AppEvents 90 days (issue 310); the rest of the diagnostics stay at 30.
    var telemetry = TextOf(Render<Privacy>().Find("[data-testid=privacy-telemetry]"));
    var retention = TextOf(Render<Privacy>().Find("[data-testid=privacy-retention]"));

    telemetry.Should().Contain("Diagnostics are kept 30 days").And.Contain("kept 90 days");
    retention.Should().Contain("90 days");
  }

  [Fact]
  public void SayWhichScreensAndButtonsAndLessonStepsAreRecorded()
  {
    var telemetry = TextOf(Render<Privacy>().Find("[data-testid=privacy-telemetry]"));

    telemetry.Should().Contain("which screens you opened and which buttons you pressed")
      .And.Contain("LEARN TO PLAY").And.Contain("features were switched on");
  }

  [Fact]
  public void SayTheFontsComeFromHossItself()
  {
    TextOf(Render<Privacy>().Find("[data-testid=privacy-third-parties]")).Should().Contain("fonts are served by Hoss itself");
  }

  [Fact]
  public void SayItCoversTheIosAppAndWhatTheAppSends()
  {
    var page = Render<Privacy>();

    TextOf(page.Find(".lead")).Should().Contain("the Hoss iOS app");
    TextOf(page.Find("[data-testid=privacy-app]")).Should().Contain("same server").And.Contain("Safari");
  }

  [Fact]
  public void CountTheSameStoredThingsInTheAppsSectionAsInTheList()
  {
    var page = Render<Privacy>();
    var listed = page.FindAll("[data-testid=privacy-device] li:has(code[data-key])");
    var appOnly = listed.Count(li => TextOf(li).Contains("only the iOS app keeps this"));

    (listed.Count - appOnly, appOnly).Should().Be((13, 3), "the page counts them in words");
    TextOf(page.Find("[data-testid=privacy-device]")).Should().Contain("up to thirteen things").And.Contain("three more");
    TextOf(page.Find("[data-testid=privacy-app]")).Should().Contain("the same things").And.Contain("three of its own")
      .And.NotContain("five things");
  }

  [Fact]
  public void LinkToTheSupportPage()
  {
    Render<Privacy>().FindAll("a[href='/support']").Should().NotBeEmpty();
  }
}
