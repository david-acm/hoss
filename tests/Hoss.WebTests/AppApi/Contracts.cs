namespace Hoss.WebTests.AppApi;

/// <summary>Where the contract files live: <c>contracts/</c> at the repository root.</summary>
public static class Contracts
{
  /// <summary>What the current code's app sends (written by <see cref="AppApiRecorder"/>).</summary>
  public static string Current => PathOf("app-api.json");

  /// <summary>What the latest released app build sends: the baseline the server must keep working.</summary>
  public static string Released => PathOf("app-api.released.json");

  /// <summary>The switch: <c>off</c> until the app is live, then <c>on</c>.</summary>
  public static string Switch => PathOf("app-live");

  private static string PathOf(string file) => Path.Combine(Root, "contracts", file);

  /// <summary>A folder of the repository's sources (<c>src/Hoss.Ui</c>), for checks that read the code.</summary>
  public static string Source(string folder) => Path.Combine(Root, folder);

  private static string Root
  {
    get
    {
      for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
          return dir.FullName;
      throw new InvalidOperationException("No Hoss.sln above the test binaries: run the tests from the repository.");
    }
  }
}
