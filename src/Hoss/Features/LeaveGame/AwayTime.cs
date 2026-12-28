using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Hoss.Features.LeaveGame;

/// <summary>Stub: how long a player may be away (docs/away.md).</summary>
public sealed class AwayTime(IConfiguration configuration, ILogger<AwayTime> log)
{
  public const string Key = "Hoss:AwaySeconds";
  public const int Default = 10;

  public TimeSpan? Limit => configuration is null || log is null ? null : null;

  public static (int Seconds, string? Problem) From(string? written) => throw new NotImplementedException(written);
}
