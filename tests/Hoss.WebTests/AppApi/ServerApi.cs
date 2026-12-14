using Microsoft.AspNetCore.Routing;

namespace Hoss.WebTests.AppApi;

/// <summary>What the server accepts, read from its route table (stub).</summary>
public sealed record ServerApi(IReadOnlyList<ServerRoute> Routes, IReadOnlyList<ServerHub> Hubs)
{
  public static ServerApi From(EndpointDataSource endpoints) => throw new NotImplementedException();
}

public sealed record ServerRoute(
  string Method,
  string Route,
  IReadOnlyList<ServerParam> Query,
  IReadOnlyList<ServerParam> Headers,
  IReadOnlyDictionary<string, string>? Body,
  IReadOnlySet<string> RequiredFields);

public sealed record ServerParam(string Name, bool Required);

public sealed record ServerHub(string Route, IReadOnlyList<HubCall> Methods);
