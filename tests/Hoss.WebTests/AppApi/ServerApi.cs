using System.Reflection;
using Hoss.Features.GetGame;
using Hoss.Features.QuickReactions;
using Hoss.Features.SummaryReady;
using JasperFx.CodeGeneration.Frames;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.SignalR;
using Wolverine.Http;

namespace Hoss.WebTests.AppApi;

/// <summary>
/// What the server accepts, read from its route table (ASP.NET's <see cref="EndpointDataSource"/>, where every Wolverine
/// endpoint carries its <see cref="HttpChain"/>): each route with the query values, headers and body it reads, and each
/// SignalR hub with its methods. Nothing is printed from the host's configuration. For the read check each route also
/// carries the reply it sends (<see cref="ServerRoute.Reply"/>), and <see cref="Sends"/> what is not a route's reply: an
/// error's ProblemDetails (<c>problem</c>), each push (<c>push GameChanged</c>) and what each hub method returns (<c>hub React</c>).
/// </summary>
public sealed record ServerApi(IReadOnlyList<ServerRoute> Routes, IReadOnlyList<ServerHub> Hubs)
{
  /// <summary>What the server sends outside a route's reply, by the name an <see cref="AppRead"/> gives it.</summary>
  public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Sends { get; init; } =
    new Dictionary<string, IReadOnlyDictionary<string, string>>();

  /// <summary>
  /// The pushes the server sends to a game's group, by hub message. SignalR sends them untyped
  /// (<c>Clients.Group(..).SendAsync(name, payload)</c>), so they are named here, beside the code that sends them:
  /// <c>Realtime/GameChangedHandler</c> pushes <c>GameView.For(game, viewer: null)</c> and <c>GameHub.React</c> relays a
  /// <see cref="ReactionSent"/>.
  /// </summary>
  public static readonly IReadOnlyDictionary<string, Type> Pushes = new Dictionary<string, Type>
  {
    [Hoss.Realtime.GameChangedHandler.Method] = typeof(GameResponse),
    [QuickReactions.ReactedMethod] = typeof(ReactionSent),
    [SummaryReady.ReadyMethod] = typeof(SummaryReadyNotice),
  };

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
    var sends = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["problem"] = JsonShape.TreeOf(typeof(ProblemDetails)) };
    foreach (var (message, type) in Pushes)
      sends[$"push {message}"] = JsonShape.TreeOf(type);
    var answers = all.Select(e => e.Metadata.GetMetadata<HubMetadata>()).OfType<HubMetadata>().Select(h => h.HubType).Distinct()
      .SelectMany(OwnMethods)
      .Select(m => (m.Name, Returns: ResultOf(m.ReturnType)))
      .Where(m => m.Returns is not null);
    foreach (var (name, returns) in answers)
      sends[$"hub {name}"] = JsonShape.TreeOf(returns!);
    return new ServerApi(routes, hubs) { Sends = sends };
  }

  /// <summary>
  /// The type a successful call sends back: the endpoint's return type with <c>Task</c>, the cascading tuple (its first
  /// item is the reply), <c>Results&lt;Ok&lt;T&gt;, ...&gt;</c> and <c>Ok&lt;T&gt;</c> unwrapped. Null when nothing is sent back.
  /// </summary>
  public static Type? ResultOf(Type type)
  {
    while (type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(Task<>) || type.GetGenericTypeDefinition() == typeof(ValueTask<>)))
      type = type.GetGenericArguments()[0];
    if (type == typeof(void) || type == typeof(Task) || type == typeof(ValueTask))
      return null;
    if (type.IsGenericType && type.FullName!.StartsWith("System.ValueTuple`", StringComparison.Ordinal))
      return ResultOf(type.GetGenericArguments()[0]);
    if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Ok<>))
      return type.GetGenericArguments()[0];
    if (type.IsGenericType && type.Namespace == typeof(Ok<>).Namespace && type.Name.StartsWith("Results`", StringComparison.Ordinal))
      return type.GetGenericArguments().Select(ResultOf).FirstOrDefault(t => t is not null);
    return typeof(IResult).IsAssignableFrom(type) ? null : type;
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
      body is null ? null : JsonShape.FieldsOf(body), body is null ? new HashSet<string>() : JsonShape.RequiredFieldsOf(body))
    {
      Reply = ResultOf(chain.Method.Method.ReturnType) is { } reply ? JsonShape.TreeOf(reply) : null,
    };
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
    .. OwnMethods(hub)
      .Select(m => new HubCall(m.Name, [.. m.GetParameters().Where(p => p.ParameterType != typeof(CancellationToken)).Select(JsonShape.Of)])),
  ];

  /// <summary>The hub's own methods: not SignalR's (OnConnectedAsync, OnDisconnectedAsync, Dispose) nor object's.</summary>
  private static IEnumerable<MethodInfo> OwnMethods(Type hub) =>
    hub.GetMethods(BindingFlags.Public | BindingFlags.Instance)
      .Where(m => !m.IsSpecialName && !m.GetBaseDefinition().DeclaringType!.IsAssignableFrom(typeof(Hub)));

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
  IReadOnlySet<string> RequiredFields)
{
  /// <summary>The reply a successful call sends, by <see cref="JsonShape.TreeOf"/> (null: no body comes back).</summary>
  public IReadOnlyDictionary<string, string>? Reply { get; init; }
}

public sealed record ServerParam(string Name, bool Required);

/// <summary>A SignalR hub the server maps, with its methods.</summary>
public sealed record ServerHub(string Route, IReadOnlyList<HubCall> Methods);
