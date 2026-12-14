using System.Reflection;
using JasperFx.CodeGeneration.Frames;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.SignalR;
using Wolverine.Http;

namespace Hoss.WebTests.AppApi;

/// <summary>
/// What the server accepts, read from its route table (ASP.NET's <see cref="EndpointDataSource"/>, where every Wolverine
/// endpoint carries its <see cref="HttpChain"/>): each route with the query values, headers and body it reads, and each
/// SignalR hub with its methods. Nothing is printed from the host's configuration.
/// </summary>
public sealed record ServerApi(IReadOnlyList<ServerRoute> Routes, IReadOnlyList<ServerHub> Hubs)
{
  public static ServerApi From(EndpointDataSource endpoints)
  {
    var all = endpoints.Endpoints.OfType<RouteEndpoint>().ToList();
    var routes = all
      .Where(e => e.Metadata.GetMetadata<HttpChain>() is not null)
      .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? []).Select(m => RouteOf(m, e)))
      .ToList();
    var hubs = all
      .Where(e => e.Metadata.GetMetadata<HubMetadata>() is not null && e.Metadata.GetMetadata<NegotiateMetadata>() is null)
      .Select(e => new ServerHub(e.RoutePattern.RawText!, MethodsOf(e.Metadata.GetMetadata<HubMetadata>()!.HubType)))
      .ToList();
    return new ServerApi(routes, hubs);
  }

  private static ServerRoute RouteOf(string method, RouteEndpoint endpoint)
  {
    var chain = endpoint.Metadata.GetMetadata<HttpChain>()!;
    var routeValues = endpoint.RoutePattern.Parameters.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var body = chain.RequestType is { } type && type != typeof(void) ? type : null;

    // The endpoint's own method, then its middleware (SeatGuard, an endpoint's Before): a guard that reads a header can
    // turn the request away without it, so a header a guard reads is required.
    var methods = new[] { (Method: chain.Method.Method, Guard: false) }
      .Concat(chain.Middleware.OfType<MethodCall>().Select(m => (m.Method, Guard: true)));
    var query = new List<ServerParam>();
    var headers = new List<ServerParam>();
    foreach (var (info, guard) in methods)
      foreach (var parameter in info.GetParameters())
      {
        if (parameter.GetCustomAttribute<FromHeaderAttribute>() is { } header)
          headers.Add(new ServerParam(header.Name ?? parameter.Name!, guard || !JsonShape.Of(parameter).EndsWith('?')));
        else if (!routeValues.Contains(parameter.Name!) && parameter.ParameterType != body && IsQueryValue(parameter.ParameterType))
          query.Add(new ServerParam(parameter.Name!, parameter.ParameterType.IsValueType && Nullable.GetUnderlyingType(parameter.ParameterType) is null));
      }

    return new ServerRoute(method, endpoint.RoutePattern.RawText!, Distinct(query), Distinct(headers),
      body is null ? null : JsonShape.FieldsOf(body), body is null ? new HashSet<string>() : JsonShape.RequiredFieldsOf(body));
  }

  private static IReadOnlyList<ServerParam> Distinct(List<ServerParam> parameters) =>
    [.. parameters.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g => new ServerParam(g.Key, g.Any(p => p.Required)))];

  private static bool IsQueryValue(Type type)
  {
    type = Nullable.GetUnderlyingType(type) ?? type;
    return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(Guid) || type == typeof(decimal)
      || type == typeof(DateTime) || type == typeof(DateTimeOffset);
  }

  private static IReadOnlyList<HubCall> MethodsOf(Type hub) =>
  [
    // The hub's own methods: not SignalR's (OnConnectedAsync, OnDisconnectedAsync, Dispose) nor object's.
    .. hub.GetMethods(BindingFlags.Public | BindingFlags.Instance)
      .Where(m => !m.IsSpecialName && !m.GetBaseDefinition().DeclaringType!.IsAssignableFrom(typeof(Hub)))
      .Select(m => new HubCall(m.Name, [.. m.GetParameters().Where(p => p.ParameterType != typeof(CancellationToken)).Select(JsonShape.Of)])),
  ];

  /// <summary>
  /// A route by the shape of its path: literal segments (any case) and a placeholder per route value, whatever its name or
  /// constraint (<c>/api/games/{gameId:int}/hands</c> and <c>/api/games/{id}/hands</c> are the same route).
  /// </summary>
  public static string PathShape(string route) =>
    "/" + string.Join("/", RoutePatternFactory.Parse(route).PathSegments.Select(s =>
      s.Parts is [RoutePatternLiteralPart literal] ? literal.Content.ToLowerInvariant()
      : s.Parts is [RoutePatternParameterPart] ? "{}"
      : string.Concat(s.Parts.Select(p => p is RoutePatternLiteralPart l ? l.Content.ToLowerInvariant() : "{}"))));
}

/// <summary>
/// One route the server answers: the query values and headers it reads (<see cref="ServerParam.Required"/>: it fails or
/// turns the request away without them) and, when it reads a body, its fields by <see cref="JsonShape"/>.
/// </summary>
public sealed record ServerRoute(
  string Method,
  string Route,
  IReadOnlyList<ServerParam> Query,
  IReadOnlyList<ServerParam> Headers,
  IReadOnlyDictionary<string, string>? Body,
  IReadOnlySet<string> RequiredFields);

public sealed record ServerParam(string Name, bool Required);

/// <summary>A SignalR hub the server maps, with its methods.</summary>
public sealed record ServerHub(string Route, IReadOnlyList<HubCall> Methods);
