namespace Hoss.UiTests.Legal;

/// <summary>
/// The privacy page names everything the browser keeps and every third party the page loads from. These guards fail
/// when code starts keeping something new, so the page and docs/privacy-inventory.md are updated in the same change.
/// </summary>
public sealed class PrivacyInventoryShould
{
  // The only code that keeps anything in the browser: the seat (SeatMemory), the last bot level (BotLevelMemory), the
  // Sound and Vibration choices (SettingsMemory), the release notes seen (WhatsNewMemory), the iOS app's last feature flags (FeatureMemory), the
  // player's record on this device (RecordMemory) and the theme (HossThemeProvider).
  private static readonly string[] KnownStorage =
  [
    Path.Combine("src", "Hoss.Ui", "SeatMemory.cs"),
    Path.Combine("src", "Hoss.Ui", "BotLevelMemory.cs"),
    Path.Combine("src", "Hoss.Ui", "SettingsMemory.cs"),
    Path.Combine("src", "Hoss.Ui", "WhatsNewMemory.cs"),
    Path.Combine("src", "Hoss.Ui", "FeatureMemory.cs"),
    Path.Combine("src", "Hoss.Ui", "Records", "RecordMemory.cs"),
    Path.Combine("src", "Hoss.Ui", "Theme", "HossThemeProvider.razor"),
    Path.Combine("src", "Hoss.Ui", "Pages", "FeedbackInbox.razor.js"),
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

  [Fact]
  public void ListEverySettingTheDeviceRemembers()
  {
    var inventory = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "privacy-inventory.md"));
    var row = inventory.Split('\n').Single(l => l.StartsWith("| `hoss-settings`"));
    var fields = typeof(Hoss.Ui.SettingsMemory.Stored).GetProperties().Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]);

    foreach (var field in fields)
      row.Should().Contain($"\"{field}\":bool", "every field hoss-settings holds is listed in docs/privacy-inventory.md");
    row.Should().Contain("\"music\":bool");
  }

  [Fact]
  public void LoadNoScriptStyleOrFontFromAnotherSite()
  {
    var app = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Web", "Components", "App.razor"));

    app.Should().NotContainAny(["http://", "https://", "//"], "a third-party script, stylesheet or font CDN must be declared on the privacy page");
  }

  [Fact]
  public void LoadNoScriptStyleOrFontFromAnotherSiteInTheIosApp()
  {
    var page = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Shell", "wwwroot", "index.html"));

    page.Should().NotContainAny(["http://", "https://", "//"], "the app's page loads its own files only");
  }

  private static IEnumerable<string> Sources(string root) =>
    new[] { "src/Hoss.Ui", "src/Hoss.Web", "src/Hoss.Shell" }
      .SelectMany(dir => Directory.EnumerateFiles(Path.Combine(root, dir), "*.*", SearchOption.AllDirectories))
      .Where(f => f.EndsWith(".razor") || f.EndsWith(".cs") || f.EndsWith(".js"))
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
               && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
               && !f.Contains($"Internal{Path.DirectorySeparatorChar}Generated"));

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
