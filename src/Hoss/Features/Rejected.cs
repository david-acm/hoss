using System.Reflection;
using Hoss.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hoss.Features;

/// <summary>A broken rule as an HTTP result: it logs the rule and answers <see cref="Rejection"/>'s 400 when it is sent.</summary>
public sealed class Rejected(int gameId, IHossError error) : IResult, IEndpointMetadataProvider
{
  /// <summary>The first broken rule in a decider's answer; null when the command was allowed.</summary>
  public static Rejected? From(IReadOnlyList<object> decided, int gameId) =>
    decided.OfType<IHossError>().FirstOrDefault() is { } error ? new(gameId, error) : null;

  public Task ExecuteAsync(HttpContext httpContext) =>
    Rejection.From([error], gameId, httpContext.RequestServices.GetRequiredService<ILogger<Rejection>>())!.ExecuteAsync(httpContext);

  public static void PopulateMetadata(MethodInfo method, EndpointBuilder builder) =>
    builder.Metadata.Add(new ProducesResponseTypeMetadata(StatusCodes.Status400BadRequest, typeof(ProblemDetails), ["application/problem+json"]));
}
