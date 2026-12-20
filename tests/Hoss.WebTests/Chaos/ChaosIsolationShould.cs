using System.Reflection;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// The chaos seams (#90) live in the test harness only, so nothing can switch one on in production: no production
/// assembly references this test assembly, and none defines a <c>Chaos*</c> type. No host, no container.
/// </summary>
[Trait("Category", "Chaos")]
public class ChaosIsolationShould
{
  private static readonly Assembly[] Production =
    [typeof(Hoss.CritterStack).Assembly, typeof(Hoss.Ui.GameSession).Assembly, typeof(Program).Assembly];

  [Fact]
  public void Load_the_three_production_assemblies() =>
    Production.Select(a => a.GetName().Name).Should().BeEquivalentTo(["Hoss", "Hoss.Ui", "Hoss.Web"]);

  [Fact]
  public void Keep_production_assemblies_from_referencing_the_test_harness() =>
    Production.SelectMany(a => a.GetReferencedAssemblies().Select(r => $"{a.GetName().Name} -> {r.Name}"))
      .Where(edge => edge.EndsWith("Hoss.WebTests", StringComparison.Ordinal) || edge.Contains("Tests", StringComparison.Ordinal))
      .Should().BeEmpty("production code never references a test assembly, where the fault seams live");

  [Fact]
  public void Keep_chaos_types_out_of_production() =>
    Production.SelectMany(a => a.GetTypes())
      .Where(t => t.Name.StartsWith("Chaos", StringComparison.Ordinal))
      .Select(t => t.FullName)
      .Should().BeEmpty("a Chaos* type in production could be switched on by configuration");

  [Fact]
  public void Define_the_seams_in_the_test_harness() =>
    typeof(Harness.Chaos.ChaosAppFixture).Assembly.GetTypes()
      .Where(t => t.Name.StartsWith("Chaos", StringComparison.Ordinal) && t.IsPublic && !t.Name.EndsWith("Should", StringComparison.Ordinal))
      .Select(t => t.Namespace).Distinct()
      .Should().Equal(["Hoss.WebTests.Harness.Chaos"], "the seams are registered only by the chaos host, from one place");
}
