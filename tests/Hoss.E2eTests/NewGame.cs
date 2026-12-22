using System.Net;
using System.Net.Http.Json;
using Hoss.Features.CreateGame;

namespace Hoss.E2eTests;

/// <summary>
/// Creates a game through the API. The server picks a random six-digit code and answers 409 when that code is
/// already taken (CreateGameEndpoint: "the client simply tries again"); an E2E shard creates hundreds of games,
/// so a test that reads the first reply as final fails now and then (#293). This asks again.
/// </summary>
internal static class NewGame
{
  /// <summary>The code of a new game, asking again while the code drawn is taken.</summary>
  internal static async Task<int> CreateAsync(HttpClient api)
  {
    for (var attempt = 0; attempt < 3; attempt++)
    {
      using var response = await api.PostAsync("/api/games", null);
      if (response.StatusCode == HttpStatusCode.Conflict)
        continue;
      response.EnsureSuccessStatusCode();
      return (await response.Content.ReadFromJsonAsync<CreateGameResponse>())!.GameId;
    }

    throw new InvalidOperationException("Couldn't create a game.");
  }
}
