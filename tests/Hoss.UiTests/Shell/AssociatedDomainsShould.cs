using System.Xml;
using System.Xml.Linq;

namespace Hoss.UiTests.Shell;

public sealed class AssociatedDomainsShould
{
  [Fact]
  public void Sign_the_app_with_the_public_domain_association()
  {
    var entitlements = Path.Combine(Ios(), "Entitlements.plist");
    File.Exists(entitlements).Should().BeTrue();

    using var reader = XmlReader.Create(entitlements, new XmlReaderSettings
    {
      DtdProcessing = DtdProcessing.Ignore,
      XmlResolver = null,
    });
    var dictionary = XDocument.Load(reader).Root!.Element("dict")!;
    var key = dictionary.Elements("key")
      .SingleOrDefault(element => element.Value == "com.apple.developer.associated-domains");

    key.Should().NotBeNull();
    key!.ElementsAfterSelf().First().Elements("string")
      .Select(element => element.Value)
      .Should().Contain("applinks:playhoss.app");

    var project = XDocument.Load(Path.Combine(RepositoryRoot(), "src", "Hoss.Shell", "Hoss.Shell.csproj"));
    project.Descendants("CodesignEntitlements")
      .Select(element => element.Value)
      .Should().Contain("Platforms/iOS/Entitlements.plist");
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
