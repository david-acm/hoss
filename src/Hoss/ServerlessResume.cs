using Microsoft.Data.SqlClient;

namespace Hoss;

/// <summary>
/// Connection settings for a database that auto-pauses (#96). Azure SQL serverless answers the first connection after a
/// pause with error 40613 at once, while it resumes (usually within a minute); SqlClient retries that error on open, but
/// by default only twice, 10 s apart, for an Azure SQL endpoint: about 20 s, not a minute. A long Connect Timeout alone
/// does not help, since the attempt fails fast rather than hanging.
/// </summary>
public static class ServerlessResume
{
  /// <summary>Retries on open, <see cref="RetryInterval"/> apart: with the first attempt, about a minute of resume covered.</summary>
  public const int RetryCount = 6;

  public const int RetryInterval = 10;

  /// <summary>
  /// <paramref name="connectionString"/> with <see cref="RetryCount"/> and <see cref="RetryInterval"/>, unless it names its
  /// own <c>ConnectRetryCount</c> or <c>ConnectRetryInterval</c> (those win). Everything else is kept as written.
  /// </summary>
  public static string WithRetries(string connectionString)
  {
    var settings = new SqlConnectionStringBuilder(connectionString);
    if (!settings.ShouldSerialize(nameof(SqlConnectionStringBuilder.ConnectRetryCount)))
      settings.ConnectRetryCount = RetryCount;
    if (!settings.ShouldSerialize(nameof(SqlConnectionStringBuilder.ConnectRetryInterval)))
      settings.ConnectRetryInterval = RetryInterval;
    return settings.ConnectionString;
  }
}
