using Microsoft.Extensions.Configuration;
using Wolverine.Http;

namespace Hoss.Features.GetAppVersion;

public static class GetAppVersionEndpoint
{
  [WolverineGet(AppVersionPolicy.Route)]
  public static AppVersionPolicy Get(IConfiguration configuration) => new(null, null);
}
