using Hoss.Testing;

namespace Hoss.WebTests.Harness;

public class SqlServerImageShould
{
  [Fact]
  public void Be_the_SQL_Server_2025_image_pinned_by_digest() =>
    SqlServerImage.Name.Should().MatchRegex(@"^mcr\.microsoft\.com/mssql/server:2025-[a-z0-9.-]+@sha256:[0-9a-f]{64}$");

  [Fact]
  public void Be_written_only_in_the_tests_dockerfile()
  {
    // Any other copy (a fixture, a script, a workflow, docker-compose.yml) would drift from the pinned one.
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (!File.Exists(Path.Combine(root.FullName, "Hoss.sln")))
      root = root.Parent ?? throw new InvalidOperationException("Hoss.sln not found above the test assembly");

    var copies = Directory.EnumerateFiles(root.FullName, "*", SearchOption.AllDirectories)
      .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or ".git" or "node_modules"))
      .Where(path => Path.GetExtension(path) is ".cs" or ".sh" or ".yml" or ".yaml" or "" or ".json")
      .Where(path => File.ReadAllText(path).Contains("mcr.microsoft.com/" + "mssql/server"))   // split: not a copy itself
      .Select(path => Path.GetRelativePath(root.FullName, path).Replace('\\', '/'));

    copies.Should().BeEquivalentTo(["tests/sql/Dockerfile"]);
  }
}
