namespace Hoss.Ui;

public sealed class GameSession(HttpClient http)
{
  public string Name { get; set; } = "";

  public HttpClient Http => http;
}
