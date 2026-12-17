using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Hoss.UiTests.Shell;

/// <summary>
/// The iOS app's Info.plist (src/Hoss.Shell/Platforms/iOS/Info.plist) and its localized InfoPlist.strings: the store
/// readiness fixes, checked on Linux because the app only builds on a Mac. An iPhone is portrait only (the table has no
/// phone landscape layout: the web shows TURN YOUR PHONE UPRIGHT, the app never turns), an iPad takes every orientation
/// (split view needs all four), and the app is listed in English and Spanish (docs/spanish-glossary.md).
/// </summary>
public sealed partial class IosInfoPlistShould
{
  private const string Portrait = "UIInterfaceOrientationPortrait";

  private static readonly string[] AllFour =
  [
    Portrait, "UIInterfaceOrientationPortraitUpsideDown",
    "UIInterfaceOrientationLandscapeLeft", "UIInterfaceOrientationLandscapeRight",
  ];

  private static readonly string[] Languages = ["en", "es"];

  [Fact]
  public void KeepAnIphoneUpright()
  {
    Strings(Value(InfoPlist(), "UISupportedInterfaceOrientations"))
      .Should().Equal([Portrait], "a sideways phone has no table to show");
  }

  [Fact]
  public void TurnAnIpadEveryWay()
  {
    Strings(Value(InfoPlist(), "UISupportedInterfaceOrientations~ipad"))
      .Should().BeEquivalentTo(AllFour, "iPad multitasking needs all four orientations");
  }

  [Fact]
  public void ListTheAppInEnglishAndSpanish()
  {
    var plist = InfoPlist();

    Strings(Value(plist, "CFBundleLocalizations")).Should().BeEquivalentTo(Languages);
    Value(plist, "CFBundleDevelopmentRegion").Value.Should().Be("en");
  }

  [Fact]
  public void HaveAnInfoPlistStringsForEveryLanguage()
  {
    // MAUI bundles Platforms/iOS/Resources/** at the bundle's root, so <lang>.lproj lands where iOS and the App Store
    // look for the app's languages.
    foreach (var language in Languages)
      File.Exists(StringsFile(language)).Should().BeTrue($"{language}.lproj/InfoPlist.strings declares the language");
  }

  [Fact]
  public void TranslateTheSameKeysInEveryLanguage()
  {
    var english = Keys(StringsFile("en"));

    english.Should().NotBeEmpty();
    foreach (var language in Languages)
      Keys(StringsFile(language)).Should().BeEquivalentTo(english, $"{language}.lproj must translate every key");
  }

  [Fact]
  public void NameTheAppHossInEveryLanguage()
  {
    // A name, never translated (docs/spanish-glossary.md).
    foreach (var language in Languages)
      Entries(StringsFile(language)).Should().Contain(new KeyValuePair<string, string>("CFBundleDisplayName", "Hoss"));
  }

  private static IEnumerable<string> Keys(string path) => Entries(path).Keys;

  private static Dictionary<string, string> Entries(string path) =>
    Entry().Matches(File.ReadAllText(path)).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

  [GeneratedRegex(@"^\s*""([^""]+)""\s*=\s*""((?:[^""\\]|\\.)*)""\s*;", RegexOptions.Multiline)]
  private static partial Regex Entry();

  private static string StringsFile(string language) =>
    Path.Combine(Ios(), "Resources", $"{language}.lproj", "InfoPlist.strings");

  private static List<string> Strings(XElement array) => array.Elements("string").Select(s => s.Value).ToList();

  private static XElement Value(XElement dict, string key)
  {
    var found = dict.Elements("key").SingleOrDefault(k => k.Value == key);
    found.Should().NotBeNull($"Info.plist declares {key}");
    return found!.ElementsAfterSelf().First();
  }

  private static XElement InfoPlist()
  {
    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
    using var reader = XmlReader.Create(Path.Combine(Ios(), "Info.plist"), settings);
    return XDocument.Load(reader).Root!.Element("dict")!;
  }

  private static string Ios() => Path.Combine(RepositoryRoot(), "src", "Hoss.Shell", "Platforms", "iOS");

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
