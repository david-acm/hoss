using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The tests build paths with <c>Path.Join</c>, not <c>Path.Combine</c> (#176): Combine drops its earlier parts when a
/// later one is rooted, so CodeQL flags every call ("may silently drop its earlier arguments") and each PR that adds
/// a test helper got the same false alert. Join keeps every part, so the alert does not apply.
/// </summary>
public sealed class PathJoinShould
{
  // Split so this file does not match itself.
  private const string Combine = "Path." + "Combine(";

  [Fact]
  public void BuildEveryTestPathWithJoin()
  {
    var tests = Path.Join(Repository.Root(), "tests");
    var offences = Directory.EnumerateFiles(tests, "*.cs", SearchOption.AllDirectories)
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                  && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
      .Where(f => File.ReadAllText(f).Contains(Combine, StringComparison.Ordinal))
      .Select(f => Path.GetRelativePath(tests, f))
      .Order(StringComparer.Ordinal);

    offences.Should().BeEmpty("tests join known relative parts with Path.Join, which CodeQL does not flag (#176)");
  }
}
