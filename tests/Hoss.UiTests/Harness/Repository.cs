namespace Hoss.UiTests.Harness;

/// <summary>The repository the tests were built from, for tests that read a source file or a shipped asset.</summary>
public static class Repository
{
  public static string Root()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
