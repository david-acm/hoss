using System.Text.RegularExpressions;
using System.Xml.Linq;
using Hoss.Features.Usage;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The iOS app's privacy manifest (src/Hoss.Shell/Platforms/iOS/Resources/PrivacyInfo.xcprivacy) and the App Privacy
/// answers the owner publishes (the answers in docs/ios-release.md, cross-referenced in docs/privacy-inventory.md) must name
/// the same data types: Apple compares the label with the manifest, so a type in one and not the other is a mismatch the
/// owner would sign. The device id and the telemetry read with it are linked to the user (the owner's decision); nothing
/// tracks.
/// </summary>
public sealed partial class PrivacyManifestShould
{
  // Apple's manifest keys and the names App Store Connect shows for them ("Section → Type").
  private static readonly Dictionary<string, string> AppleNames = new()
  {
    ["NSPrivacyCollectedDataTypeOtherUserContent"] = "User Content → Other User Content",
    ["NSPrivacyCollectedDataTypeGameplayContent"] = "User Content → Gameplay Content",
    ["NSPrivacyCollectedDataTypeCustomerSupport"] = "User Content → Customer Support",
    ["NSPrivacyCollectedDataTypeOtherDiagnosticData"] = "Diagnostics → Other Diagnostic Data",
    ["NSPrivacyCollectedDataTypePerformanceData"] = "Diagnostics → Performance Data",
    ["NSPrivacyCollectedDataTypeProductInteraction"] = "Usage Data → Product Interaction",
    ["NSPrivacyCollectedDataTypeDeviceID"] = "Identifiers → Device ID",
  };

  [Fact]
  public void DeclareEveryDataTypeTheAppPrivacyDraftLists()
  {
    var declared = Collected().Select(c => AppleNames.GetValueOrDefault(c.Type, c.Type));

    declared.Should().BeEquivalentTo(DraftedTypes(),
      "PrivacyInfo.xcprivacy and docs/ios-release.md's App Privacy answers must declare the same data types");
  }

  [Fact]
  public void NameEveryDeclaredDataTypeInThePrivacyInventory()
  {
    var inventory = File.ReadAllText(Path.Join(RepositoryRoot(), "docs", "privacy-inventory.md"));

    foreach (var type in Collected())
      inventory.Should().Contain(AppleNames[type.Type].Split(" → ")[1],
        "docs/privacy-inventory.md says what the iOS manifest declares");
  }

  [Fact]
  public void DeclareTheUsageEventsAsProductInteractionForAnalytics()
  {
    Enum.GetValues<UsageEvent>().Should().NotBeEmpty("the app sends usage events (POST /api/usage)");

    var interaction = Collected().Should().ContainSingle(c => c.Type == "NSPrivacyCollectedDataTypeProductInteraction").Subject;

    interaction.Purposes.Should().Equal("NSPrivacyCollectedDataTypePurposeAnalytics");
  }

  [Fact]
  public void DeclareTheDeviceIdForAnalytics()
  {
    Device.Header.Should().NotBeEmpty("the app sends its device id (X-Hoss-Device)");

    var device = Collected().Should().ContainSingle(c => c.Type == "NSPrivacyCollectedDataTypeDeviceID").Subject;

    device.Purposes.Should().Equal("NSPrivacyCollectedDataTypePurposeAnalytics");
  }

  [Theory]
  [InlineData("NSPrivacyCollectedDataTypeOtherDiagnosticData")]
  [InlineData("NSPrivacyCollectedDataTypePerformanceData")]
  public void DeclareTheDiagnosticsForAppFunctionalityAndAnalytics(string type)
  {
    // The owner's decision: the server's request telemetry (errors, durations) keeps the game running and is also read
    // on the telemetry dashboard for usage.
    var diagnostics = Collected().Should().ContainSingle(c => c.Type == type).Subject;

    diagnostics.Purposes.Should().BeEquivalentTo(
      ["NSPrivacyCollectedDataTypePurposeAppFunctionality", "NSPrivacyCollectedDataTypePurposeAnalytics"]);
  }

  [Fact]
  public void LinkTheDeviceIdAndItsTelemetryToTheUser()
  {
    // The owner's decision: the telemetry keeps the device id beside a game and seat, and the database keeps the name
    // typed for that seat, so the two can be joined.
    Collected().Where(c => c.Linked).Select(c => c.Type).Should().BeEquivalentTo(
      "NSPrivacyCollectedDataTypeDeviceID",
      "NSPrivacyCollectedDataTypeProductInteraction",
      "NSPrivacyCollectedDataTypePerformanceData",
      "NSPrivacyCollectedDataTypeOtherDiagnosticData");
  }

  [Fact]
  public void LinkTheSameDataTypesAsTheAppPrivacyDraft()
  {
    var drafted = DraftBullets().ToDictionary(b => b.Type, b => !b.Text.Contains("not linked", StringComparison.Ordinal));

    Collected().ToDictionary(c => AppleNames[c.Type], c => c.Linked).Should().BeEquivalentTo(drafted,
      "PrivacyInfo.xcprivacy and docs/ios-release.md's App Privacy answers must link the same data types");
  }

  [Fact]
  public void TrackNothing()
  {
    Value(Manifest(), "NSPrivacyTracking").Name.LocalName.Should().Be("false");
    Collected().Should().AllSatisfy(c => c.Tracking.Should().BeFalse($"{c.Type} is not used for tracking"));
  }

  private sealed record CollectedType(string Type, bool Linked, bool Tracking, IReadOnlyList<string> Purposes);

  private static List<CollectedType> Collected() =>
    Value(Manifest(), "NSPrivacyCollectedDataTypes").Elements("dict")
      .Select(d => new CollectedType(
        Value(d, "NSPrivacyCollectedDataType").Value,
        Value(d, "NSPrivacyCollectedDataTypeLinked").Name.LocalName == "true",
        Value(d, "NSPrivacyCollectedDataTypeTracking").Name.LocalName == "true",
        Value(d, "NSPrivacyCollectedDataTypePurposes").Elements("string").Select(s => s.Value).ToList()))
      .ToList();

  // The bullets "- *Section → Type*: ..." of the "App Privacy (published)" section of docs/ios-release.md.
  private static IEnumerable<string> DraftedTypes() => DraftBullets().Select(b => b.Type);

  // Each bullet's type with its own text, line breaks folded to spaces.
  private static List<(string Type, string Text)> DraftBullets()
  {
    var doc = File.ReadAllText(Path.Join(RepositoryRoot(), "docs", "ios-release.md"));
    var start = doc.IndexOf("## App Privacy", StringComparison.Ordinal);
    start.Should().BeGreaterThan(-1, "docs/ios-release.md has the App Privacy answers");
    var end = doc.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
    var section = end < 0 ? doc[start..] : doc[start..end];
    return DraftBullet().Matches(section)
      .Select(m => (m.Groups[1].Value, Whitespace().Replace(m.Groups[2].Value, " ")))
      .ToList();
  }

  [GeneratedRegex(@"^[ ]*- \*([^*]+ → [^*]+)\*:(.*?)(?=^[ ]*- |\z)", RegexOptions.Multiline | RegexOptions.Singleline)]
  private static partial Regex DraftBullet();

  [GeneratedRegex(@"\s+")]
  private static partial Regex Whitespace();

  private static XElement Value(XElement dict, string key) =>
    dict.Elements("key").Single(k => k.Value == key).ElementsAfterSelf().First();

  private static XElement Manifest()
  {
    var path = Path.Join(RepositoryRoot(), "src", "Hoss.Shell", "Platforms", "iOS", "Resources", "PrivacyInfo.xcprivacy");
    var settings = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore, XmlResolver = null };
    using var reader = System.Xml.XmlReader.Create(path, settings);
    return XDocument.Load(reader).Root!.Element("dict")!;
  }

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
