using System.Xml;

namespace Hoss.UiTests;

/// <summary>
/// The iOS app (src/Hoss.Shell) only builds on a Mac, so a broken XML file in it is first seen by the slow iOS checks.
/// Every XML file of the shell must parse here: a comment holding "--" (e.g. a CSS custom property's name) broke the
/// app's build once (release 26, MainPage.xaml).
/// </summary>
public sealed class ShellXmlShould
{
  private static readonly string[] XmlExtensions = [".xaml", ".csproj", ".plist", ".xcprivacy", ".svg", ".xml"];

  public static TheoryData<string> ShellXmlFiles()
  {
    var root = RepositoryRoot();
    var shell = Path.Combine(root, "src", "Hoss.Shell");
    var data = new TheoryData<string>();
    foreach (var file in Directory.EnumerateFiles(shell, "*", SearchOption.AllDirectories)
               .Where(f => XmlExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
               .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                           && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
               .Order(StringComparer.Ordinal))
      data.Add(Path.GetRelativePath(root, file));
    return data;
  }

  [Theory]
  [MemberData(nameof(ShellXmlFiles))]
  public void ParseEveryXmlFileOfTheIosApp(string file)
  {
    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
    using var reader = XmlReader.Create(Path.Combine(RepositoryRoot(), file), settings);

    var read = () => { while (reader.Read()) { } };

    read.Should().NotThrow($"{file} must be well-formed XML: the iOS app's build parses it");
  }

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
