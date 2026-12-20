using Microsoft.Data.SqlClient;

namespace Hoss.Tests.Storage;

/// <summary>The connection settings that let the app ride out an auto-paused Azure SQL database resuming (#96).</summary>
public class ServerlessResumeShould
{
  private const string Production =
    "Server=tcp:sql-hoss.database.windows.net,1433;Database=sqldb-hoss;Authentication=Active Directory Managed Identity;" +
    "User Id=00000000-0000-0000-0000-000000000000;Encrypt=True;TrustServerCertificate=False;Connect Timeout=90";

  [Fact]
  public void Retry_the_open_for_about_a_minute_on_the_production_connection_string()
  {
    var settings = new SqlConnectionStringBuilder(ServerlessResume.WithRetries(Production));

    (settings.ConnectRetryCount, settings.ConnectRetryInterval).Should().Be((6, 10));
    (settings.ConnectRetryCount * settings.ConnectRetryInterval).Should().BeGreaterThanOrEqualTo(60, "a resume usually takes up to a minute")
      .And.BeLessThanOrEqualTo(settings.ConnectTimeout, "every retry has to fit in the connect timeout");
  }

  [Fact]
  public void Keep_everything_else_as_written()
  {
    var settings = new SqlConnectionStringBuilder(ServerlessResume.WithRetries(Production));
    var written = new SqlConnectionStringBuilder(Production);

    settings.Remove("ConnectRetryCount");
    settings.Remove("ConnectRetryInterval");
    settings.ConnectionString.Should().Be(written.ConnectionString);
  }

  [Fact]
  public void Leave_retry_settings_the_connection_string_names_alone()
  {
    var settings = new SqlConnectionStringBuilder(ServerlessResume.WithRetries(Production + ";ConnectRetryCount=0"));

    settings.ConnectRetryCount.Should().Be(0, "an explicit setting wins");
    settings.ConnectRetryInterval.Should().Be(10);
  }
}
