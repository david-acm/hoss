namespace Hoss.Ui;

/// <summary>This visit's HTTP client, shared by everything that calls the API for one page load or app launch.</summary>
public sealed class VisitClient
{
  public VisitClient(HttpClient http) => Http = http;

  public HttpClient Http { get; }

  public Guid VisitId { get; }

  public void UseDevice(Guid device) => throw new NotImplementedException();
}
