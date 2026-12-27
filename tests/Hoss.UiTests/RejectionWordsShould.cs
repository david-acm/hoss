using Hoss.Domain;
using Hoss.Ui;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// How <see cref="GameSession"/> words a rule error (docs/decisions/0010-server-sends-results.md): its own words for every
/// title it knows, so the wording stays in the app; the server's plain <c>detail</c> only for a title it does not know (a
/// rule added after this build); and "Something went wrong" only when there is neither.
/// </summary>
public sealed class RejectionWordsShould : IDisposable
{
  private const int Code = 4242;
  private static readonly string Ready = $"/api/games/{Code}/players/1/ready";

  private readonly FakeApi _api = new() { Game = new(Code, [new(1, "Alice", Team.NorthSouth, 0, false, 0)], false, []) };

  private readonly HttpClient _http;

  public RejectionWordsShould() => _http = new HttpClient(_api, disposeHandler: false) { BaseAddress = new Uri("http://localhost/") };

  public void Dispose() => _http.Dispose();

  private async Task<GameSession> ReadyRejectedAsync(string title, string? detail)
  {
    _api.Reject(HttpMethod.Post, Ready, title, detail);
    var session = new GameSession(new VisitClient(_http));
    await session.LoadAsync(Code, playerId: 1);
    await session.ReadyAsync();
    return session;
  }

  [Fact]
  public async Task Keep_its_own_words_for_a_rule_it_knows()
  {
    var session = await ReadyRejectedAsync(nameof(PlayerAlreadyReady), "The server's own sentence.");

    session.Error.Should().Be("You're already ready.");
  }

  [Fact]
  public async Task Show_the_servers_plain_words_for_a_rule_it_does_not_know()
  {
    var session = await ReadyRejectedAsync("TableIsClosedForTheNight", "This table is closed for the night.");

    session.Error.Should().Be("This table is closed for the night.");
  }

  [Fact]
  public async Task Say_something_went_wrong_for_an_unknown_rule_without_words()
  {
    var session = await ReadyRejectedAsync("TableIsClosedForTheNight", detail: null);

    session.Error.Should().Be("Something went wrong (400).");
  }
}
