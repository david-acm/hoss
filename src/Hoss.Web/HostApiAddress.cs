namespace Hoss.Web;

/// <summary>Where this host's own pages call the API and the hub (issue 477).</summary>
public static class HostApiAddress
{
  /// <summary>The setting that names the address.</summary>
  public const string Setting = "Api:Address";

  public static IServiceCollection AddHossApiAddress(this IServiceCollection services) => services;   // not built yet
}
