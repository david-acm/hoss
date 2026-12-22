namespace Hoss.Load;

/// <summary>
/// The production guard (docs/load-testing.md#the-guard): a load run never goes to prod. Refuses the prod app's own host,
/// playhoss.app and every host under it, and any host with <c>-prod</c> in its name; there is no override. A plain
/// <c>http</c> target is allowed only on loopback (a local host); anything else must be <c>https</c>.
/// </summary>
public static class TargetGuard
{
  /// <summary>The prod Container App's own address (infra/env/prod.bicepparam).</summary>
  public const string ProdAppHost = "ca-hoss-web-prod.proudriver-b3ea80e9.centralus.azurecontainerapps.io";

  /// <summary>The prod custom domain: it and every host under it (www.playhoss.app included) are prod.</summary>
  public const string ProdDomain = "playhoss.app";

  /// <summary>The exit code of a refused target.</summary>
  public const int RefusedExitCode = 2;

  /// <summary>Null when <paramref name="target"/> may be loaded, else why not.</summary>
  public static string? Refusal(string? target)
  => throw new NotImplementedException();
}
