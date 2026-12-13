namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// Which seeds a seeded run (#98) plays: <c>CHAOS_SEED</c> (the first, default 1) and <c>CHAOS_COUNT</c> (how many in a row,
/// default 1). With <c>CHAOS_RESULTS</c> set, each seed's outcome (or its failure dump) is written there as
/// <c>seed-&lt;n&gt;.txt</c>, for the nightly workflow to upload.
/// </summary>
public static class ExploreSeeds
{
  public const string SeedVariable = "CHAOS_SEED";

  public static IEnumerable<int> FromEnvironment()
  {
    var first = int.TryParse(Environment.GetEnvironmentVariable(SeedVariable), out var seed) ? seed : 1;
    var count = int.TryParse(Environment.GetEnvironmentVariable("CHAOS_COUNT"), out var n) && n > 0 ? n : 1;
    return Enumerable.Range(0, count).Select(i => first + i);
  }

  public static async Task SaveAsync(int seed, string text)
  {
    if (Environment.GetEnvironmentVariable("CHAOS_RESULTS") is not { Length: > 0 } folder)
      return;
    Directory.CreateDirectory(folder);
    await File.WriteAllTextAsync(Path.Combine(folder, $"seed-{seed}.txt"), text);
  }
}

/// <summary>
/// A seeded-run theory: skipped unless <c>CHAOS_SEED</c> is set, so a plain <c>dotnet test</c> (and CI's per-PR run, which
/// also filters <c>Category!=ChaosExplore</c>) never plays one.
/// </summary>
public sealed class ExploreTheoryAttribute : TheoryAttribute
{
  public ExploreTheoryAttribute()
  {
    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ExploreSeeds.SeedVariable)))
      Skip = $"A seeded chaos run: set {ExploreSeeds.SeedVariable} (CHAOS_SEED=1 dotnet test tests/Hoss.WebTests --filter Category=ChaosExplore)";
  }
}
