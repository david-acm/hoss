namespace Hoss.UiTests.Legal;

/// <summary>
/// The privacy page names everything the browser keeps and every third party the page loads from. These guards fail
/// when code starts keeping something new, so the page and docs/privacy-inventory.md are updated in the same change.
/// </summary>
public sealed class PrivacyInventoryShould
{
  // The only code that keeps anything in the browser: the seat (SeatMemory), the last bot level (BotLevelMemory), the
  // name and the way in this device last played under (PlayerMemory), the
  // Sound and Vibration choices (SettingsMemory), the release notes seen (WhatsNewMemory), whether the reaction fan has peeked (ReactionHintMemory), the iOS app's last feature flags (FeatureMemory), the
  // player's record on this device (RecordMemory), where a learner is in the lesson (LessonMemory), the theme (HossThemeProvider), and for the tab only the feedback
  // inbox's key (FeedbackInbox) and when the page last reloaded itself (ErrorCard).
  private static readonly string[] KnownStorage =
  [
    Path.Join("src", "Hoss.Ui", "SeatMemory.cs"),
    Path.Join("src", "Hoss.Ui", "BotLevelMemory.cs"),
    Path.Join("src", "Hoss.Ui", "LessonMemory.cs"),
    Path.Join("src", "Hoss.Ui", "PlayerMemory.cs"),
    Path.Join("src", "Hoss.Ui", "SettingsMemory.cs"),
    Path.Join("src", "Hoss.Ui", "WhatsNewMemory.cs"),
    Path.Join("src", "Hoss.Ui", "ReactionHintMemory.cs"),
    Path.Join("src", "Hoss.Ui", "FeatureMemory.cs"),
    Path.Join("src", "Hoss.Ui", "AppVersionMemory.cs"),
    Path.Join("src", "Hoss.Ui", "SupporterMemory.cs"),
    Path.Join("src", "Hoss.Ui", "ReviewAsk.cs"),
    Path.Join("src", "Hoss.Ui", "TipPromptMemory.cs"),
    Path.Join("src", "Hoss.Ui", "Records", "RecordMemory.cs"),
    Path.Join("src", "Hoss.Ui", "Theme", "HossThemeProvider.razor"),
    Path.Join("src", "Hoss.Ui", "Pages", "FeedbackInbox.razor.js"),
    Path.Join("src", "Hoss.Ui", "Layout", "ErrorCard.razor.js"),
  ];

  [Fact]
  public void KeepNothingInTheBrowserThePrivacyPageDoesNotName()
  {
    var root = RepositoryRoot();
    var storing = Sources(root)
      .Where(f => File.ReadAllText(f) is var text
        && (text.Contains("localStorage") || text.Contains("sessionStorage") || text.Contains("document.cookie") || text.Contains("indexedDB")))
      .Select(f => Path.GetRelativePath(root, f))
      .Where(f => !f.Contains($"Pages{Path.DirectorySeparatorChar}Legal{Path.DirectorySeparatorChar}"));

    storing.Should().BeEquivalentTo(KnownStorage, "new browser storage must be added to Privacy.razor and docs/privacy-inventory.md");
  }

  // The only code that reads a device sensor: the landing page's and lobby's snow follows the tilt (hoss-snow.js), and
  // the iOS app lets its web view read it without asking (MotionPermission). Read on the device, never kept or sent.
  private static readonly string[] KnownSensors =
  [
    Path.Join("src", "Hoss.Ui", "wwwroot", "hoss-snow.js"),
    Path.Join("src", "Hoss.Shell", "Platforms", "iOS", "MotionPermission.cs"),
  ];

  [Fact]
  public void NameEverySensorThePageReads()
  {
    var root = RepositoryRoot();
    var reading = Sources(root)
      .Where(f => File.ReadAllText(f) is var text
        && (text.Contains("deviceorientation", StringComparison.OrdinalIgnoreCase) || text.Contains("devicemotion", StringComparison.OrdinalIgnoreCase)))
      .Select(f => Path.GetRelativePath(root, f))
      .Where(f => !f.Contains($"Pages{Path.DirectorySeparatorChar}Legal{Path.DirectorySeparatorChar}"));

    reading.Should().BeEquivalentTo(KnownSensors, "a new sensor read must be added to Privacy.razor and docs/privacy-inventory.md");
    File.ReadAllText(Path.Join(root, "src", "Hoss.Ui", "Pages", "Legal", "Privacy.razor"))
      .Should().Contain("data-testid=\"privacy-tilt\"", "the privacy page says what the tilt is used for");
    File.ReadAllText(Path.Join(root, "docs", "privacy-inventory.md")).Should().Contain("hoss-snow.js");
  }

  [Fact]
  public void ListEverySettingTheDeviceRemembers()
  {
    var inventory = File.ReadAllText(Path.Join(RepositoryRoot(), "docs", "privacy-inventory.md"));
    var row = inventory.Split('\n').Single(l => l.StartsWith("| `hoss-settings`"));
    var fields = typeof(Hoss.Ui.SettingsMemory.Stored).GetProperties().Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]);

    foreach (var field in fields)
      row.Should().Contain($"\"{field}\":", "every field hoss-settings holds is listed in docs/privacy-inventory.md");
    row.Should().Contain("\"music\":bool");
    row.Should().Contain("\"language\":\"en\"/\"es\"", "the language a player picked (the Spanish flag)");
  }

  [Fact]
  public void LoadNoScriptStyleOrFontFromAnotherSite()
  {
    var app = File.ReadAllText(Path.Join(RepositoryRoot(), "src", "Hoss.Web", "Components", "App.razor"));

    app.Should().NotContainAny(["http://", "https://", "//"], "a third-party script, stylesheet or font CDN must be declared on the privacy page");
  }

  [Fact]
  public void LoadNoScriptStyleOrFontFromAnotherSiteInTheIosApp()
  {
    var page = File.ReadAllText(Path.Join(RepositoryRoot(), "src", "Hoss.Shell", "wwwroot", "index.html"));

    page.Should().NotContainAny(["http://", "https://", "//"], "the app's page loads its own files only");
  }

  private static IEnumerable<string> Sources(string root) =>
    new[] { "src/Hoss.Ui", "src/Hoss.Web", "src/Hoss.Shell" }
      .SelectMany(dir => Directory.EnumerateFiles(Path.Join(root, dir), "*.*", SearchOption.AllDirectories))
      .Where(f => f.EndsWith(".razor") || f.EndsWith(".cs") || f.EndsWith(".js"))
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
               && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
               && !f.Contains($"Internal{Path.DirectorySeparatorChar}Generated"));

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
