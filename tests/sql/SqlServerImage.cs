namespace Hoss.Testing;

/// <summary>
/// The SQL Server 2025 image every test host starts: the <c>FROM</c> line of <c>tests/sql/Dockerfile</c>, the one place
/// it is written (pinned by digest; Dependabot's docker entry for <c>/tests/sql</c> bumps it). Linked into each test
/// project that starts a container, with the Dockerfile copied next to the test assembly.
/// </summary>
internal static class SqlServerImage
{
  public static string Name { get; } = Read();

  private static string Read()
  {
    var dockerfile = Path.Combine(AppContext.BaseDirectory, "sql", "Dockerfile");
    var from = File.ReadLines(dockerfile).Select(line => line.Trim()).FirstOrDefault(line => line.StartsWith("FROM "));
    return from?["FROM ".Length..].Trim() ?? throw new InvalidOperationException($"{dockerfile} has no FROM line");
  }
}
