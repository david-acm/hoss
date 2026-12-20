using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hoss.WebTests.AppApi;

/// <summary>
/// The requests one build of the app sends to the server (docs/decisions/0009-app-api-compatibility.md): every HTTP
/// call of <c>GameSession</c>, by method, route template, query names, headers and body fields, and the hub it joins.
/// <c>contracts/app-api.json</c> is the current code's (<see cref="AppApiRecorder"/> writes it); <c>contracts/app-api.released.json</c>
/// is the one recorded when an app build was released, with <see cref="Release"/> naming that build. <see cref="Reads"/> is
/// the other direction: every reply and push the app reads, field by field (null in a baseline recorded before reads were).
/// </summary>
public sealed record AppApiContract(string? Release, IReadOnlyList<AppRequest> Requests, AppHub Hub, IReadOnlyList<AppRead>? Reads = null)
{
  public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
  {
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
  };

  public static AppApiContract Read(string path) =>
    JsonSerializer.Deserialize<AppApiContract>(File.ReadAllText(path), Json)
    ?? throw new InvalidOperationException($"{path} is not an app API contract.");

  public string ToJson() => JsonSerializer.Serialize(this, Json) + "\n";
}

/// <summary>
/// One shape of request: <paramref name="Calls"/> are the <c>GameSession</c> methods that send it; <paramref name="Route"/>
/// is a template (<c>/api/games/{gameId}/players/{playerId}/bots</c>); <paramref name="Body"/> maps each JSON field to its
/// <see cref="JsonShape"/> (null: no body).
/// </summary>
public sealed record AppRequest(
  IReadOnlyList<string> Calls,
  string Method,
  string Route,
  IReadOnlyList<string> Query,
  IReadOnlyList<string> Headers,
  IReadOnlyDictionary<string, string>? Body)
{
  public override string ToString() => $"{Method} {Route}{(Query.Count == 0 ? "" : "?" + string.Join("&", Query))} ({string.Join(", ", Calls)})";
}

/// <summary>The SignalR hub the app connects to and the hub methods it invokes.</summary>
public sealed record AppHub(string Route, IReadOnlyList<HubCall> Invokes);

/// <summary>A hub method by name, with the <see cref="JsonShape"/> of each argument.</summary>
public sealed record HubCall(string Method, IReadOnlyList<string> Args);

/// <summary>
/// One reply or push the app reads, and every field it reads there by <see cref="JsonShape.TreeOf"/>. <paramref name="From"/>
/// names where it comes from: a route (<c>GET /api/games/{gameId}</c>), <c>problem</c> (any error's ProblemDetails),
/// <c>push GameChanged</c> (a hub message) or <c>hub React</c> (what a hub method returns).
/// </summary>
public sealed record AppRead(string From, IReadOnlyDictionary<string, string> Fields)
{
  public override string ToString() => $"reads {From}";
}
