using System.Text.RegularExpressions;

namespace Hoss.UiTests;

/// <summary>
/// The site's content security policy allows no eval (src/Hoss.Web/SecurityHeaders.cs, #295). Playwright's
/// <c>WaitForFunctionAsync</c> evals its string in the page: the first check runs inside Playwright's own call, which
/// the policy lets through, but every later poll is the page's own eval and is refused. A function is evaled once
/// and then only called, so only a plain expression fails, and only when it is not already true at the first check
/// (#450). Every E2E wait passes a function.
/// </summary>
public sealed partial class E2eWaitsShould
{
  [Fact]
  public void PassAFunctionToWaitForFunctionSoTheSitesPolicyLetsEveryPollRun()
  {
    var root = RepositoryRoot();
    var offences = Directory.EnumerateFiles(Path.Join(root, "tests/Hoss.E2eTests"), "*.cs", SearchOption.AllDirectories)
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
               && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
      .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetRelativePath(root, f), Line: i + 1, Text: line)))
      .Where(l => PlainExpressionWait().IsMatch(l.Text))
      .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}");

    offences.Should().BeEmpty("a plain expression is evaled on every poll, which the site's policy refuses");
  }

  // A one-line string literal straight after WaitForFunctionAsync( that does not start like a function: "(", "async",
  // "function" or a single parameter's "x =>". A raw string (""") and a constant (Settled, Playing(...)) start on
  // another line, where each of them is a function today.
  [GeneratedRegex(@"WaitForFunctionAsync\(\s*\$?@?""(?!""|\s*(\(|async\b|function\b|[A-Za-z_]\w*\s*=>))")]
  private static partial Regex PlainExpressionWait();

  private static string RepositoryRoot()
  {
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
      dir = dir.Parent;
    return dir?.FullName ?? throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
