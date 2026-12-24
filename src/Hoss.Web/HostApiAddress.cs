using Hoss.Ui;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace Hoss.Web;

/// <summary>
/// Where this host's own pages call the API and the hub (issue 477): the <see cref="Setting"/> setting, which Azure gets from
/// <c>infra/modules/workload.bicep</c>, or, without it (local runs, the tests), the address the server listens on.
/// </summary>
public static class HostApiAddress
{
  /// <summary>The setting that names the address (<c>Api__Address</c> as an environment variable).</summary>
  public const string Setting = "Api:Address";

  /// <summary>Registers the <see cref="ApiAddress"/>, worked out when the first page opens: the server is listening by then.</summary>
  public static IServiceCollection AddHossApiAddress(this IServiceCollection services) =>
    services.AddSingleton(sp => new ApiAddress(
      sp.GetRequiredService<IConfiguration>()[Setting] is { Length: > 0 } configured ? new Uri(configured) : Listening(sp)));

  /// <summary>The server's own address, plain HTTP first; "every address of this machine" is reached as localhost.</summary>
  private static Uri Listening(IServiceProvider sp)
  {
    var addresses = sp.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
    var bound = addresses.Select(BindingAddress.Parse).OrderBy(a => a.Scheme == Uri.UriSchemeHttp ? 0 : 1).FirstOrDefault()
      ?? throw new InvalidOperationException($"{Setting} is not configured, and the server lists no address it listens on.");
    var host = bound.Host is "[::]" or "0.0.0.0" or "*" or "+" ? "localhost" : bound.Host;
    return new UriBuilder(bound.Scheme, host, bound.Port).Uri;
  }
}
