using System.Text.RegularExpressions;

namespace Hoss.UiTests;

/// <summary>
/// A CSS comment ends at the first <c>*/</c>, wherever it falls: "(--from-*/--to-* on its wrapper)" closed one early,
/// the rest of the sentence became part of the next selector, and the browser dropped that whole rule without a word
/// (#472: the swap's card never crossed the felt and stayed in the middle of it, face down).
/// </summary>
public sealed partial class CssCommentsShould
{
  [Fact]
  public void EndEveryCommentWhereItsAuthorMeantTo()
  {
    var root = RepositoryRoot();
    var offences = new[] { "src/Hoss.Ui", "src/Hoss.Web" }
      .SelectMany(dir => Directory.EnumerateFiles(Path.Join(root, dir), "*.css", SearchOption.AllDirectories))
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
               && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
      .SelectMany(f => StrayClosings(File.ReadAllText(f)).Select(line => $"{Path.GetRelativePath(root, f)}:{line}"));

    offences.Should().BeEmpty("a */ outside a comment means a comment closed early and swallowed the rule after it");
  }

  [Fact]
  public void FindACommentThatClosedEarly()
  {
    const string css = "/* fine */\n.a { color: var(--x); }\n/* moves (--from-*/--to-* on its wrapper). */\n.b { animation: none; }\n";

    StrayClosings(css).Should().Equal(3);
  }

  /// <summary>The lines of every <c>*/</c> left once each comment is taken out from its <c>/*</c> to the first <c>*/</c>.</summary>
  private static IEnumerable<int> StrayClosings(string css)
  {
    var blanked = Comment().Replace(css, comment => new string(comment.Value.Select(c => c == '\n' ? '\n' : ' ').ToArray()));
    return Closing().Matches(blanked).Select(m => blanked[..m.Index].Count(c => c == '\n') + 1);
  }

  [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
  private static partial Regex Comment();

  [GeneratedRegex(@"\*/")]
  private static partial Regex Closing();

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
