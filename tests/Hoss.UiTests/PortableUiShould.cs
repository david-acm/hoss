using System.Reflection;
using Hoss.Domain;
using Hoss.Ui;

namespace Hoss.UiTests;

/// <summary>
/// The UI runs where the server can't: in the iOS app's web view, which has no ASP.NET Core runtime
/// (docs/decisions/0008-shared-contracts.md). So Hoss.Ui and the kernel it reads (Hoss.Shared) reference neither the
/// server core (Hoss) nor Polecat, Wolverine or the ASP.NET Core shared framework, only Blazor's components and the
/// SignalR client; and nothing in the UI picks a Blazor Server render mode, which only the web host's App.razor does.
/// </summary>
public class PortableUiShould
{
  private static readonly Assembly Ui = typeof(GameSession).Assembly;

  private static readonly Assembly Kernel = typeof(Card).Assembly;

  /// <summary>What a Blazor component library may use from ASP.NET Core: the components, and the SignalR client.</summary>
  private static readonly string[] ClientSide = ["Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.SignalR", "Microsoft.AspNetCore.Http.Connections"];

  [Fact]
  public void Keep_the_ui_off_the_server_core_and_its_frameworks() =>
    References(Ui).Where(ServerSide).Should().BeEmpty("Hoss.Ui must run in a web view with no ASP.NET Core runtime");

  [Fact]
  public void Keep_the_kernel_to_the_base_class_library()
  {
    Kernel.GetName().Name.Should().Be("Hoss.Shared");
    References(Kernel).Where(name => !name.StartsWith("System", StringComparison.Ordinal) && name != "netstandard")
      .Should().BeEmpty("the domain kernel and the wire records are plain .NET");
  }

  [Theory]
  [InlineData("src/Hoss.Ui/Hoss.Ui.csproj")]
  [InlineData("src/Hoss.Shared/Hoss.Shared.csproj")]
  public void Name_no_server_project_or_framework_in_the_project_file(string project)
  {
    var text = File.ReadAllText(Path.Combine(RepositoryRoot(), project));

    text.Should().NotContain("FrameworkReference", "Microsoft.AspNetCore.App has no iOS runtime pack")
      .And.NotContain("Sdk.Web")
      .And.NotContain("Hoss.csproj")
      .And.NotContain("Hoss.Web.csproj")
      .And.NotContain("Polecat")
      .And.NotContain("Wolverine");
  }

  [Fact]
  public void Leave_the_render_mode_to_the_web_host()
  {
    var offences = Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src", "Hoss.Ui"), "*.*", SearchOption.AllDirectories)
      .Where(path => path.EndsWith(".razor", StringComparison.Ordinal) || path.EndsWith(".cs", StringComparison.Ordinal))
      .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
      .Where(path => File.ReadAllText(path) is var text && (text.Contains("@rendermode", StringComparison.Ordinal) || text.Contains("RenderMode", StringComparison.Ordinal)))
      .Select(path => Path.GetRelativePath(RepositoryRoot(), path));

    offences.Should().BeEmpty("a web view has no Blazor Server circuit; App.razor in Hoss.Web picks the render mode");
  }

  private static IEnumerable<string> References(Assembly assembly) =>
    assembly.GetReferencedAssemblies().Select(name => name.Name!);

  private static bool ServerSide(string name) =>
    name == "Hoss" || name.StartsWith("Hoss.Web", StringComparison.Ordinal)
    || name.StartsWith("Polecat", StringComparison.Ordinal) || name.StartsWith("Wolverine", StringComparison.Ordinal)
    || name.StartsWith("JasperFx", StringComparison.Ordinal) || name.StartsWith("Microsoft.Data.SqlClient", StringComparison.Ordinal)
    || (name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) && !ClientSide.Any(allowed => name.StartsWith(allowed, StringComparison.Ordinal)));

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
